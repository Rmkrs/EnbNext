using System.Text;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>A line of text the player types in, with its caret (0x80 bytes, vtable 00AFDA10; textgadg.cpp). Managed: the text element, the model
/// and the caret are counted render objects. Type: +0x80.</summary>
public unsafe class EnbTextGadget : EnbInputGadget
{
    private const uint File = 0x00B91874;

    /// <summary>The bits of <see cref="Flags7C"/> that are this class's (00B08CAC..00B08CC0; the others are the text's,
    /// <see cref="EnbStringEditor.Flags14"/>).</summary>
    public const uint Centred = 0x80, FromTheLeft = 0x100, Scrolls = 0x400, KeepsItsModel = 0x800, Blinks = 0x1000;

    /// <summary>+0x44: the text element.</summary>
    public EnbInterfaceTextElementRenderObj? Text44;
    /// <summary>+0x48: the model the text is cut to, or none.</summary>
    public EnbRenderObjClass? Model48;
    /// <summary>+0x4C: the caret.</summary>
    public EnbRect3DOwnedRenderObj? Caret4C;
    /// <summary>+0x54: GetTickCount when the caret changed last, 0 after a change of the text.</summary>
    public uint BlinkTime54;
    /// <summary>+0x58: how much of the model's width the text may take.</summary>
    public float Width58 = 1f;
    /// <summary>+0x5C: shown as stars.</summary>
    public bool AsStars5C;
    /// <summary>+0x60..+0x74: the box of the part of the model the text hangs on.</summary>
    public EnbAABoxClass Box60;
    /// <summary>+0x78: how far the text stands from the left side of that box.</summary>
    public float Left78;
    /// <summary>+0x7C: the constructor's flags.</summary>
    public uint Flags7C;

    /// <summary>006AA810(window, max length, style name, model, flags, characters) (RET 0x18; raw): the input gadget; the model counted; a name
    /// that is none or empty is asserted (00B918BC, line 0x15C). A caret (00685680); the text element on the model, or without the flag 0x800 on
    /// the outermost one that holds it; the box of the part its style names. With the flag 0x100 the distance from the box's left side.</summary>
    public EnbTextGadget(IEnbLocalInterfaceOwner? window, int maxLength, ReadOnlySpan<byte> styleName, EnbRenderObjClass? model, uint flags, byte* characters)
        : base(maxLength, flags, characters)
    {
        Model48 = model;
        model?.AddRef();
        Flags7C = flags;
        if (styleName.IsEmpty || styleName[0] == 0) EnbRetailReport.ReportAssertionFailure(0x00B918BC, File, 0x15C);
        Caret4C = new EnbRect3DOwnedRenderObj(window);
        var top = model!;
        if ((flags & KeepsItsModel) == 0)
            while (top.GetContainer() is { } holder) top = holder;
        Text44 = new EnbInterfaceTextElementRenderObj(styleName, top, null);
        var part = top.GetSubObjectByName(Encoding.Latin1.GetString(Text44.Style.String10.Text))!;
        Box60 = part.GetBoundingBox();
        part.ReleaseRef();
        if ((flags & FromTheLeft) == 0) return;
        Text44.ValidateTransform();
        Left78 = Text44.Transform.M14 - (float)(Box60.Center.X - Box60.Extent.X);
    }

    /// <summary>vt+0 006AAB30 -> 006AAB60 (raw): an active one hides its caret and is active no more; the text element, the caret and the model
    /// released; then the input gadget's.</summary>
    protected override void Destruct()
    {
        if (Active3C)
        {
            Caret4C!.Hide();
            SetActiveHere(false);
        }
        Text44?.ReleaseRef();
        Text44 = null;
        Caret4C?.ReleaseRef();
        Caret4C = null;
        Model48?.ReleaseRef();
        Model48 = null;
        base.Destruct();
    }

    /// <summary>vt+0x28 006AB0F0(layer) (RET 4; raw): the layer's scene for the caret (00685A30).</summary>
    public override void SetView(ref readonly EnbRenderLayer layer) => Caret4C!.SetCaretScene(layer.Scene1C);

    /// <summary>vt+0x64 006AB080(box) (RET 4; raw): the text element's box (vt+0xF4), without one the base's.</summary>
    public override void GetBox(out EnbAABoxClass box)
    {
        if (Text44 is null) base.GetBox(out box);
        else box = Text44.GetBoundingBox();
    }

    /// <summary>vt+0x74 006AACD0(on) (RET 4; raw): off hides the caret first.</summary>
    public override void SetActive(bool on)
    {
        if (!on) Caret4C!.Hide();
        SetActiveHere(on);
    }

    /// <summary>006AAD10 (raw), once a frame. After a change (<see cref="EnbInputGadget.Changed38"/>): the text (at most 0xFF characters, more is
    /// reported, 00B918E0, line 0x195) or its stars, cut to the model's width (<see cref="Cut"/>). With the flag 0x400 it stays inside the box: while
    /// active, characters fall away at the front until it is not wider than the box less the left distance on both sides, and
    /// the element is clamped to the box. Then the element's text and the caret's place. An element without a font is asserted
    /// (00B7AF10, line 0x18D), nothing more happens then.
    /// <para>Every frame: active, the element shows its active colour, or with the flag 0x1000 the caret goes on and off in Windows' blink time
    /// (on after a change of the text). Not active: the other colour and no caret.</para>
    /// <para>The front cut moves the text in the buffer, not the place Cut gave; when both cut, the line shows what lies there then,
    /// as in retail.</para></summary>
    public void Update()
    {
        bool changed = Changed38;
        Changed38 = false;
        if (changed && !UpdateText()) return;
        if (!Active3C)
        {
            Text44!.SetActiveColour(false);
            Caret4C!.Hide();
            return;
        }
        if ((Flags7C & Blinks) == 0)
        {
            Text44!.SetActiveColour(true);
            return;
        }
        uint now = EnbInputHandlers.Host!.GetTickCount();
        if (now - BlinkTime54 <= EnbInputHandlers.Host.GetCaretBlinkTime()) return;
        Caret4C!.SetHidden(!Caret4C.IsHidden() && BlinkTime54 != 0);
        BlinkTime54 = now;
    }

    private bool UpdateText()
    {
        var line = Text44!;
        if (line.Font is null)
        {
            EnbRetailReport.ReportAssertionFailure(0x00B7AF10, File, 0x18D);
            if (line.Font is null) return false;
        }
        var font = line.Font;
        int most = Text30->MaxLength08;
        if (most >= 0xFF)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B918E0, File, 0x195);
            most = 0xFF;
        }
        byte* buffer = stackalloc byte[0x100];
        int cursor;
        bool insert;
        GetText(buffer, (uint)(most + 1), &cursor, &insert, null, AsStars5C);
        byte* shown = buffer;
        if (Model48 is not null)
        {
            float half = Model48.GetBoundingBox().Extent.X * Width58;
            shown = Cut(buffer, half + half, font, &cursor);
        }
        if ((Flags7C & Scrolls) != 0)
        {
            if (Active3C)
            {
                float display = (float)EnbW3DAssetManager.Instance!.Dx8!.DisplayWidth;
                float room = (float)((float)(Box60.Extent.X + Box60.Extent.X) - (float)(Left78 + Left78)) * (float)(display * 0.0015625f);
                if (font.ScreenTextWidth(Span(buffer), display) >= room)
                {
                    byte* start = buffer, from;
                    do
                    {
                        from = start++;
                        if (!(font.ScreenTextWidth(Span(from), display) > room)) break;
                    } while (*start != 0);
                    if (*start != 0)
                    {
                        var rest = Span(from);
                        rest.CopyTo(new Span<byte>(buffer, rest.Length));
                    }
                }
            }
            line.ValidateTransform();
            float y = line.Transform.M24;
            line.SetScreenBounds(
                (int)EnbX87.Ftol((float)(Box60.Center.X - Box60.Extent.X) + Left78),
                (int)EnbX87.Ftol(y + Box60.Extent.Y),
                (int)EnbX87.Ftol((float)(Box60.Extent.X + Box60.Center.X) - Left78),
                (int)EnbX87.Ftol(y - Box60.Extent.Y));
        }
        line.SetTextWidgetText(Span(shown), 0);
        BlinkTime54 = 0;
        Caret4C!.Place(line, cursor, insert, (Flags7C & Centred) != 0);
        return true;
    }

    /// <summary>The C text with its 0.</summary>
    private static ReadOnlySpan<byte> Span(byte* text) => new(text, EnbStringEditor.StrLen(text) + 1);

    /// <summary>006AB190(text, width, font, cursor) (cdecl; thunk 0040EB1F; raw) -> the text's start: as wide as it may be on a screen of 640. A width not
    /// above 0 is reported (00B918FC, line 0x21D) and 1. Too wide: characters fall away behind the cursor from the end, then at the front, where
    /// the cursor counts down with them; below 0 is asserted (00B918F0, line 0x234).</summary>
    public static byte* Cut(byte* text, float width, EnbInterfaceFont font, int* cursor)
    {
        if (!(width > 0f))
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B918FC, File, 0x21D);
            width = 1f;
        }
        float all = font.ScreenTextWidth(Span(text), 640f);
        if (!(all > width)) return text;
        int last = EnbStringEditor.StrLen(text) - 1;
        while (*cursor < last)
        {
            all -= font.ScreenCharWidth(text[last], 640f);
            last--;
            if (!(all > width)) break;
        }
        text[last + 1] = 0;
        while (all > width)
        {
            all -= font.ScreenCharWidth(*text, 640f);
            text++;
            --*cursor;
        }
        if (*cursor < 0) EnbRetailReport.ReportAssertionFailure(0x00B918F0, File, 0x234);
        return text;
    }
}
