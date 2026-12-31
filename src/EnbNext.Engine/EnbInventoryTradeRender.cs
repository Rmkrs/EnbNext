using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>An item in a slot with what a vendor says about it (inv_trade_render.cpp; 0x90 bytes, vtable 00AFCDF0, constructor 0068FB60): its name in lines, what one costs, how many make a pile, and how many the player has. The texts are those of the
/// window's model, by the number of the slot. Type: +0x8C.</summary>
public sealed unsafe class EnbInventoryTradeRender : EnbInventoryRender
{
    /// <summary>00B905A8: inv_trade_render.cpp.</summary>
    private new const uint File = 0x00B905A8;

    private static ReadOnlySpan<byte> LayoutFile => "fa_ce02a.ini\0"u8;

    /// <summary>+0x58, +0x68: the styles of the name and of what stands below it.</summary>
    private EnbHeapString _name58, _body68;
    /// <summary>+0x78: the texts of the model, not counted.</summary>
    private EnbAttachedTextSet? _texts78;
    /// <summary>+0x7C, +0x80, +0x84, +0x88, counted: what one costs, a pile, the title of what the player has, and how many.</summary>
    private EnbInterfaceTextElementRenderObj? _cost7C, _stack80, _ownedTitle84, _owned88;

    /// <summary>0068FB60: with a level; the layout of the window is held (00B8BFA4).</summary>
    public EnbInventoryTradeRender() : base(true)
    {
        _name58.Construct();
        _body68.Construct();
        EnbInterfaceLayoutMap.Instance!.Load(EnbClientGameObject.Files!, LayoutFile);
    }

    /// <summary>0068FC50 -&gt; 0068FC80.</summary>
    protected override void Destruct()
    {
        _texts78 = null;
        EnbInterfaceLayoutMap.Instance?.Release(EnbClientGameObject.Files!, LayoutFile);
        _owned88?.ReleaseRef();
        _ownedTitle84?.ReleaseRef();
        _stack80?.ReleaseRef();
        _cost7C?.ReleaseRef();
        _owned88 = _ownedTitle84 = _stack80 = _cost7C = null;
        _body68.Destruct();
        _name58.Destruct();
        base.Destruct();
    }

    /// <summary>006902E0(model, number, name) (RET 0xC; raw at its start): the texts of the slot of that number, "cost03_name" and so on. No model: reported (line 0x98); a model without texts is asserted (line 0xA3). (A text that is not there is
    /// asserted by the texts themselves, and one stands in for it.)</summary>
    public void SetTexts(EnbRenderObjClass? model, int number, ReadOnlySpan<byte> name)
    {
        if (model is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7200C, File, 0x98);
            return;
        }
        Span<byte> style = stackalloc byte[0x80];
        Assign(ref _name58, Name(style, "WRAP_text"u8, number, name));
        Assign(ref _body68, Name(style, "WRAP_BODY"u8, number, name));
        _texts78 = EnbAttachedTexts.Instance!.Peek(model);
        if (_texts78 is null) EnbRetailReport.ReportAssertionFailure(0x00B906AC, File, 0xA3);
        _texts78?.SetLines(EnbItemExaminationWindow.TextOf(ref _name58), " \0"u8);
        Hold(ref _cost7C, Name(style, "cost"u8, number, name), model);
        Hold(ref _stack80, Name(style, "stack"u8, number, name), model);
        Hold(ref _ownedTitle84, Name(style, "owned_title"u8, number, name), model);
        Hold(ref _owned88, Name(style, "owned"u8, number, name), model);
    }

    // "%s%02d_%s", cut to its room and with a 0.
    private static ReadOnlySpan<byte> Name(Span<byte> into, ReadOnlySpan<byte> kind, int number, ReadOnlySpan<byte> name)
    {
        into.Clear();
        kind.CopyTo(into);
        var rest = into[kind.Length..^1];
        var line = new EnbCrtSnprintf(rest, "%02d_"u8);
        line.Int(number);
        rest = rest[line.End()..];
        if (name.IndexOf((byte)0) is var end and >= 0) name = name[..end];
        name[..Math.Min(name.Length, rest.Length)].CopyTo(rest);
        return into[..(into.IndexOf((byte)0) + 1)];
    }

    private static void Assign(ref EnbHeapString to, ReadOnlySpan<byte> text)
    {
        fixed (byte* p = text) to.Assign(p, (uint)text.Length - 1);
    }

    private static void Hold(ref EnbInterfaceTextElementRenderObj? to, ReadOnlySpan<byte> style, EnbRenderObjClass model)
    {
        var element = EnbAttachedTexts.Instance!.Get(style, model);
        element.AddRef();
        to?.ReleaseRef();
        to = element;
        element.SetHidden(true);
    }

    /// <summary>vt+0x2C RefreshVendorInventoryItemRenderer 0068FE10(anew) (RET 4; raw up to the number the player has): after the item's own picture, when the item is new or all is shown anew. A slot of the list without a kind of item is asserted
    /// (line 0x73) and is an "Item Unknown". Shown anew, the texts come or go with the item.</summary>
    public override void Step(bool anew)
    {
        base.Step(anew);
        int slot = Slot20;
        bool hidden = slot == -1;
        if (!hidden)
        {
            if (GetItems() is not { } data) return;
            ref var items = ref data.Items54;
            if (!anew && !items.IsNew(slot)) return;
            Span<byte> text = stackalloc byte[0x100];
            if (_cost7C is not null)
            {
                Span<byte> number = stackalloc byte[EnbNumberText.Size];
                int length = EnbNumberText.Write((long)items.GetPrice(slot), true, number);
                text.Clear();
                "Cost: "u8.CopyTo(text);
                number[..length].CopyTo(text[6..]);
                " each"u8.CopyTo(text[(6 + length)..]);
                _cost7C.SetTextWidgetText(text, 0);
            }
            if (_stack80 is not null)
            {
                int most = GetMaxStack(slot);
                if (most < 2) _stack80.SetTextWidgetText(" \0"u8, 0);
                else Show(_stack80, text, "%d per stack"u8, most, 0);
            }
            if (_owned88 is not null)
            {
                int count = 0, slots = 0;
                data.Client20?.GetSClient()?.CountOwned(items.GetItemId(slot), out count, out slots);
                if (slots >= 2) Show(_owned88, text, "Owned: %d in %d slots"u8, count, slots);
                else if (count >= 1) Show(_owned88, text, "Owned: %d"u8, count, 0);
                else _owned88.SetTextWidgetText(" \0"u8, 0);
            }
            if (_texts78 is not null)
            {
                var name = EnbItemExaminationWindow.TextOf(ref _name58);
                if (items.FindItem(slot, true) is { } item) _texts78.SetLines(name, EnbItemExaminationWindow.TextOf(ref item.Name14));
                else
                {
                    EnbRetailReport.ReportAssertionFailure(0x00B738D8, File, 0x73);
                    _texts78.SetLines(name, "Item Unknown\0"u8);
                }
                _texts78.SetLines(EnbItemExaminationWindow.TextOf(ref _body68), " \0"u8);
            }
        }
        if (!anew) return;
        _cost7C?.SetHidden(hidden);
        _stack80?.SetHidden(hidden);
        _ownedTitle84?.SetHidden(hidden);
        _owned88?.SetHidden(hidden);
        _texts78?.SetHidden(EnbItemExaminationWindow.TextOf(ref _name58), hidden);
        _texts78?.SetHidden(EnbItemExaminationWindow.TextOf(ref _body68), hidden);
    }

    private static void Show(EnbInterfaceTextElementRenderObj element, Span<byte> text, ReadOnlySpan<byte> format, int first, int second)
    {
        text.Clear();
        var line = new EnbCrtSnprintf(text[..^1], format);
        line.Int(first);
        if (second != 0) line.Int(second);
        line.End();
        element.SetTextWidgetText(text, 0);
    }
}
