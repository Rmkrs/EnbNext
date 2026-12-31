using System.Numerics;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The properties a part of the item examination shows, counted (std::vector of counted pointers, 00533CC0, 00536670, 00538970), in the order of their numbers.</summary>
public unsafe struct EnbItemPropertyList
{
    private EnbHeapVector<nint> _list;

    public void Construct() => _list.Construct();

    public readonly int Count => _list.Count;
    public readonly EnbItemProperty* this[int index] => (EnbItemProperty*)_list[index];

    /// <summary>005331B0, 00535970, 005380B0.</summary>
    public void Add(EnbItemProperty* property)
    {
        property->Counted.RefCount++;
        _list.Append((nint)property);
    }

    /// <summary>None is left; the room stays.</summary>
    public void Clear()
    {
        for (int i = 0; i < _list.Count; i++) EnbItemProperty.Release(this[i]);
        _list.Last = _list.First;
    }

    public void Destruct()
    {
        Clear();
        _list.Destruct();
    }

    // ---- std::sort of retail's library: up to 16 by insertion, more cut in two first. Those with the same number stay as they were only without a cut. ----

    /// <summary>005340A0, 00536B20, 00538D50 (decompile) with 005343A0, 00536E20, 00539050. (Those also report an entry that is none; there is none here.)</summary>
    public readonly void Sort()
    {
        var all = _list.Entries;
        if (all.Length <= 16)
        {
            Insert(all);
            return;
        }
        Cut(all);
        Insert(all[..16]);
        for (int i = 16; i < all.Length; i++) InsertUnguarded(all, i);
    }

    private static int OrderOf(nint property) => ((EnbItemProperty*)property)->Order08;

    private static void Insert(Span<nint> all)
    {
        for (int i = 1; i < all.Length; i++)
        {
            nint value = all[i];
            if (OrderOf(value) < OrderOf(all[0]))
            {
                all[..i].CopyTo(all[1..]);
                all[0] = value;
            }
            else InsertUnguarded(all, i);
        }
    }

    // 005345E0.
    private static void InsertUnguarded(Span<nint> all, int at)
    {
        nint value = all[at];
        for (; OrderOf(value) < OrderOf(all[at - 1]); at--) all[at] = all[at - 1];
        all[at] = value;
    }

    // 005344F0: the smaller part by itself, the larger one goes on.
    private static void Cut(Span<nint> all)
    {
        while (all.Length > 16)
        {
            int middle = Partition(all, OrderOf(Median(all[0], all[all.Length / 2], all[^1])));
            if (all.Length - middle <= middle)
            {
                Cut(all[middle..]);
                all = all[..middle];
            }
            else
            {
                Cut(all[..middle]);
                all = all[middle..];
            }
        }
    }

    // 00534700.
    private static nint Median(nint a, nint b, nint c)
    {
        if (OrderOf(a) < OrderOf(b)) return OrderOf(b) < OrderOf(c) ? b : OrderOf(a) < OrderOf(c) ? c : a;
        return OrderOf(a) < OrderOf(c) ? a : OrderOf(b) < OrderOf(c) ? c : b;
    }

    // 00534AE0.
    private static int Partition(Span<nint> all, int pivot)
    {
        int first = 0, last = all.Length;
        for (; ; first++)
        {
            while (OrderOf(all[first]) < pivot) first++;
            while (pivot < OrderOf(all[--last])) { }
            if (last <= first) return first;
            (all[first], all[last]) = (all[last], all[first]);
        }
    }
}

/// <summary>A line of the attributes (0x6C bytes, vtables 00AEE414 and 00AEE404) or of what is special (00AEE79C and 00AEE78C), with the gadget for its tooltip.</summary>
public sealed unsafe class EnbItemExaminationLine : EnbDynamicRow
{
    /// <summary>+0x64: not counted.</summary>
    private readonly IEnbGadgetCollection _collection64;

    /// <summary>+0x68.</summary>
    public EnbDynamicAreaGadget? Gadget68 { get; private set; }

    private EnbItemExaminationLine(IEnbGadgetCollection collection, uint flags) : base(flags) => _collection64 = collection;

    /// <summary>00533450(property, collection) (RET 8; decompile): the name, and in a row of 65 (00BE5A68) the value and the unit.</summary>
    public static EnbItemExaminationLine Attribute(EnbItemProperty* property, IEnbGadgetCollection collection)
    {
        var self = new EnbItemExaminationLine(collection, GrowX | GrowY);
        self.AddText("ATTRIBUTE00_IEI00\0"u8, EnbItemExaminationWindow.TextOf(ref property->Text), GrowX | Left);
        var row = new EnbDynamicRow(0);
        row.SetLeastSize(new Vector2(65f, 0f));
        EnbHeapString value;
        EnbItemProperty.GetValue(property, &value);
        EnbInventoryRender.Append(ref value, " "u8);
        AddText(row, "ATTRIBUTE00_VAR_IEI00\0"u8, EnbItemExaminationWindow.TextOf(ref value), Left);
        value.Destruct();
        AddText(row, "ATT00_UNIT_IEI00\0"u8, EnbItemExaminationWindow.TextOf(ref property->Units), Left);
        self.Append(row);
        row.ReleaseRef();
        self.AddTooltip(property);
        return self;
    }

    /// <summary>00538350(property, collection) (RET 8; decompile): its texts one behind the other, those that stand out bold, all of them in another style when the player does not meet it.</summary>
    public static EnbItemExaminationLine Special(EnbItemProperty* property, IEnbGadgetCollection collection)
    {
        var self = new EnbItemExaminationLine(collection, Left);
        bool met = EnbItemProperty.IsMet(property);
        EnbHeapVector<EnbItemPropertyText> texts;
        EnbItemProperty.GetTexts(property, &texts);
        for (int i = 0; i < texts.Count; i++)
        {
            ref var part = ref texts[i];
            var style = part.Bright10 ? met ? "SPECIALS00_IEI00_BOLD\0"u8 : "SPECIALS00_IEI00_BOLD_UNUSABLE\0"u8 : met ? "SPECIALS00_IEI00\0"u8 : "SPECIALS00_IEI00_UNUSABLE\0"u8;
            self.AddText(style, EnbItemExaminationWindow.TextOf(ref part.Text00), Left | Bottom);
        }
        EnbItemProperty.FreeTexts(&texts);
        self.AddTooltip(property);
        return self;
    }

    private void AddText(ReadOnlySpan<byte> font, ReadOnlySpan<byte> text, uint flags) => AddText(this, font, text, flags);

    private static void AddText(EnbDynamicRow row, ReadOnlySpan<byte> font, ReadOnlySpan<byte> text, uint flags)
    {
        var made = EnbDynamicText.Make(font, text, flags);
        row.Append(made);
        made?.ReleaseRef();
    }

    private void AddTooltip(EnbItemProperty* property)
    {
        EnbHeapString text;
        EnbItemProperty.GetTooltip(property, &text);
        if (text.Length != 0)
        {
            Gadget68 = new EnbDynamicAreaGadget(this);
            Gadget68.SetTooltip(EnbItemExaminationWindow.TextOf(ref text));
            Gadget68.Flags2C &= ~0x40u;
            _collection64.AddGadget(Gadget68, _collection64.NewId(), -2);
        }
        text.Destruct();
    }

    /// <summary>00533A90 -&gt; 00533AC0, 00538740 -&gt; 00538770.</summary>
    protected override void Destruct()
    {
        if (Gadget68 is { } gadget)
        {
            _collection64.RemoveGadget(gadget);
            if ((gadget.Flags2C & 0x200) == 0) EnbGadget.Destroy(gadget);
            Gadget68 = null;
        }
        Clear(true);
        base.Destruct();
    }
}

/// <summary>The attributes of an item (0x7C bytes, vtables 00AEE390 and 00AEE380; ui_item_examination.cpp), or what is special about it (00AEE718 and 00AEE708): a frame with a title and a line for each.</summary>
public sealed unsafe class EnbItemExaminationList : EnbDynamicBackground
{
    /// <summary>+0x64: not counted.</summary>
    private readonly IEnbGadgetCollection _collection64;
    private readonly bool _specials;
    /// <summary>+0x68.</summary>
    private EnbItemPropertyList _properties68;
    /// <summary>+0x78: the lines, counted.</summary>
    private EnbDynamicColumn? _lines78;

    /// <summary>+0x78.</summary>
    public EnbDynamicColumn Lines78 => _lines78!;

    /// <summary>00532BA0 for the attributes, 00537AD0 for the specials (collection) (RET 4; decompile). ATTRIBUTES_IEI00 is the style of the title, looked up by its name; no model of that name is asked for.</summary>
    public EnbItemExaminationList(IEnbGadgetCollection collection, bool specials) : base(specials ? "ITEM_EXAMINATION_SPECIALS"u8 : "ITEM_EXAMINATION_ATTRIBUTES"u8, GrowX | GrowY)
    {
        (_collection64, _specials) = (collection, specials);
        _properties68.Construct();
        var column = new EnbDynamicColumn(GrowX | GrowY);
        if (!specials) column.SetLeastSize(new Vector2(120f, 40f));
        var title = specials ? EnbDynamicText.Make("SPECIALS_IEI00\0"u8, "Specials\0"u8, 0) : EnbDynamicText.Make("ATTRIBUTES_IEI00\0"u8, "Attributes\0"u8, GrowX | GrowY);
        column.Append(title);
        title?.ReleaseRef();
        _lines78 = new EnbDynamicColumn(specials ? GrowX | GrowY | Left : GrowX | GrowY);
        column.Append(_lines78);
        SetContents(column);
        column.ReleaseRef();
    }

    /// <summary>00532FD0 -&gt; 00533000, 00537ED0 -&gt; 00537F00.</summary>
    protected override void Destruct()
    {
        _lines78!.Clear(true);
        SetContents(null);
        _properties68.Destruct();
        _lines78.ReleaseRef();
        _lines78 = null;
        base.Destruct();
    }

    /// <summary>005331B0, 005380B0.</summary>
    public void Take(EnbItemProperty* property) => _properties68.Add(property);

    /// <summary>00533250, 00538150: a line for each, in their order.</summary>
    public void Build()
    {
        _properties68.Sort();
        for (int i = 0; i < _properties68.Count; i++)
        {
            var line = _specials ? EnbItemExaminationLine.Special(_properties68[i], _collection64) : EnbItemExaminationLine.Attribute(_properties68[i], _collection64);
            _lines78!.Append(line);
            line.ReleaseRef();
        }
    }

    /// <summary>005333B0, 005382B0.</summary>
    public void Forget()
    {
        _lines78!.Clear(true);
        _properties68.Clear();
    }
}

/// <summary>What an item is said to be (0x78 bytes, vtables 00AEE490 and 00AEE480; ui_item_examination.cpp): a frame with a text of many lines.</summary>
public sealed unsafe class EnbItemExaminationDescription : EnbDynamicBackground
{
    /// <summary>+0x64: counted.</summary>
    private EnbDynamicLines? _lines64;
    /// <summary>+0x68.</summary>
    private EnbHeapString _text68;

    private static Vector2 Least => new(150f, 60f);

    /// <summary>+0x64.</summary>
    public EnbDynamicLines? Lines64 => _lines64;
    /// <summary>+0x68.</summary>
    public string Text68 => _text68.ToString();

    /// <summary>00534CA0 (decompile).</summary>
    public EnbItemExaminationDescription() : base("ITEM_EXAMINATION_DESCRIPTION"u8, GrowX | GrowY | Left)
    {
        _text68.Construct();
        _lines64 = EnbDynamicLines.Make("DETAILS00_IEI00\0"u8, Least, GrowX | GrowY | Left | Top);
        SetContents(_lines64);
    }

    /// <summary>00534F50 -&gt; 00534F80.</summary>
    protected override void Destruct()
    {
        Clear(true);
        _text68.Destruct();
        _lines64?.ReleaseRef();
        _lines64 = null;
        base.Destruct();
    }

    /// <summary>00535060: no text.</summary>
    public void Forget()
    {
        Set(ref _text68, default);
        _lines64?.SetText("\0"u8);
    }

    private static void Set(ref EnbHeapString to, ReadOnlySpan<byte> text)
    {
        fixed (byte* p = text) to.Assign(p, (uint)text.Length);
    }

    /// <summary>005351D0(text) (RET 4; raw): another text; the same one changes nothing.</summary>
    public void Take(ref EnbHeapString text)
    {
        if (_text68.Span.SequenceEqual(text.Span)) return;
        _text68.Assign(in text);
        _lines64?.SetLeastSize(Least);
        _lines64?.SetText(EnbItemExaminationWindow.TextOf(ref _text68));
    }
}

/// <summary>Who gives each property to the part that shows it (0x1C bytes, vtables 00AEE6CC and 00AEE6A0; ui_item_examination_property_router.cpp, constructor 00537830). A stack object; its parts are not counted, as in retail.</summary>
public readonly unsafe ref struct EnbItemPropertyRouter(EnbItemExaminationTitle title, EnbItemExaminationList attributes, EnbItemExaminationList specials, EnbItemExaminationOptions options, EnbItemExaminationDescription description)
    : IEnbItemPropertyVisitor
{
    /// <summary>00B78AB0: ui_item_examination_property_router.cpp.</summary>
    private const uint File = 0x00B78AB0;

    /// <summary>00537910(property) (RET 4; decompile): none is reported (line 0x38), and nothing more, where retail reads through the null. Then its vt+0x10 calls the slot of its kind: 00537A80, 00537A60, 00537A40, 00537A10, 005379F0,
    /// 005379B0 (the category: nothing), 005379D0, 00537990.</summary>
    public void Take(EnbItemProperty* property)
    {
        if (property == null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B78AA4, File, 0x38);
            return;
        }
        switch (property->Kind)
        {
            case EnbItemPropertyKind.Option:
                options.Take(property);
                break;
            case EnbItemPropertyKind.Special:
                specials.Take(property);
                break;
            case EnbItemPropertyKind.Attribute:
                attributes.Take(property);
                break;
            case EnbItemPropertyKind.Description:
                description.Take(ref property->Text);
                break;
            case EnbItemPropertyKind.Level:
                title.TakeLevel(property);
                break;
            case EnbItemPropertyKind.Icon:
                title.Take(property->Texture08.Get<EnbTextureClass>());
                break;
            case EnbItemPropertyKind.Name:
                title.Take(ref property->Text);
                break;
        }
    }
}

/// <summary>The window that examines an item (0xDC bytes, vtables 00AEE2C8 and, at +0x84, 00AEE298; ui_item_examination.cpp, from 00532460 to 00532610, the constructor from the decompile with a part of the raw): its icon and name,
/// what it is, its attributes, what is special about it, and what the player can switch on.</summary>
public sealed unsafe class EnbItemExaminationWindow : EnbSlotInfoWindow
{
    /// <summary>00B786DC: ui_item_examination.cpp.</summary>
    private const uint File = 0x00B786DC;

    private static ReadOnlySpan<byte> LayoutFile => "FA_IEI00.INI\0"u8;

    /// <summary>+0xB0: the list of slots, counted.</summary>
    private EnbInventoryData? _dataB0;
    /// <summary>+0xC0: 0 closed, 2 open.</summary>
    private int _stateC0;
    /// <summary>+0xC4, +0xC8, +0xCC, +0xD0, +0xD4, +0xD8, all counted.</summary>
    private EnbItemExaminationTitle? _titleC4;
    private EnbDynamicIcon? _closeC8;
    private EnbItemExaminationList? _attributesCC, _specialsD0;
    private EnbItemExaminationOptions? _optionsD4;
    private EnbItemExaminationDescription? _descriptionD8;

    /// <summary>vt+0x90 00532460.</summary>
    public EnbInventoryData? DataB0 => _dataB0;
    public EnbItemExaminationTitle TitleC4 => _titleC4!;
    public EnbItemExaminationList AttributesCC => _attributesCC!;
    public EnbItemExaminationList SpecialsD0 => _specialsD0!;
    public EnbItemExaminationOptions OptionsD4 => _optionsD4!;
    public EnbItemExaminationDescription DescriptionD8 => _descriptionD8!;

    // The text with the 0 that stands behind it.
    internal static ReadOnlySpan<byte> TextOf(ref EnbHeapString text) => text.Length == 0 ? "\0"u8 : new ReadOnlySpan<byte>(text.CStr(), (int)text.Length + 1);

    /// <summary>00531660(client, list) (RET 8). The key map of its own (+0xB4) is not here: only this, the destructor (00532361) and 00532480, which puts Escape there, touch it, and nothing reads it.</summary>
    public EnbItemExaminationWindow(IEnbInterfaceClient? client, EnbInventoryData? data) : base(client, "ITEM_EXAMINATION_MAIN"u8, 0xDC)
    {
        data?.AddRef();
        _dataB0 = data;
        ClosesA8 = ClosesA9 = false;
        EnbInterfaceLayoutMap.Instance!.Load(EnbClientGameObject.Files!, LayoutFile);
        const uint grow = EnbDynamicElement.GrowX | EnbDynamicElement.GrowY;
        _titleC4 = new EnbItemExaminationTitle();
        Add(_titleC4, 0);
        _closeC8 = EnbDynamicIcon.Make("if_x.tga", new Vector2(16f, 16f), EnbDynamicElement.Right | EnbDynamicElement.Top); // 00531630
        if (_closeC8 is null) EnbRetailReport.ReportAssertionFailure(0x00B786B0, File, 0x5A);
        else
        {
            var close = new EnbDynamicObjectGadget(_closeC8, 0x55, 3, false);
            close.SetTooltip("Close this window\0"u8);
            close.Flags2C &= ~0x40u;
            AddGadget(close, 1, -2);
            close.SetSort(-1000);
            close.Flags5C |= 8;
            Add(_closeC8, 0);
        }
        var left = new EnbDynamicColumn(grow);
        var right = new EnbDynamicColumn(grow);
        _attributesCC = new EnbItemExaminationList(this, false);
        left.Set(_attributesCC, 0);
        _descriptionD8 = new EnbItemExaminationDescription();
        left.Set(_descriptionD8, 1);
        _specialsD0 = new EnbItemExaminationList(this, true);
        right.Set(_specialsD0, 0);
        _optionsD4 = new EnbItemExaminationOptions(this);
        right.Set(_optionsD4, 1);
        Add(left, 1);
        Add(right, 1);
        left.ReleaseRef();
        right.ReleaseRef();
        if (EnbPopupMoveGadget.Make(this) is { } mover)
        {
            AddGadget(mover, 2, -2);
            mover.SetSortFrom(-1, BackGadget);
        }
    }

    /// <summary>00532190 -&gt; 005321C0 (decompile).</summary>
    protected override void Destruct()
    {
        Close();
        Clear(true);
        ClearGadgets();
        EnbInterfaceLayoutMap.Instance?.Release(EnbClientGameObject.Files!, LayoutFile);
        _descriptionD8?.ReleaseRef();
        _descriptionD8 = null;
        _optionsD4?.ReleaseRef();
        _optionsD4 = null;
        _specialsD0?.ReleaseRef();
        _specialsD0 = null;
        _attributesCC?.ReleaseRef();
        _attributesCC = null;
        _closeC8?.ReleaseRef();
        _closeC8 = null;
        _titleC4?.ReleaseRef();
        _titleC4 = null;
        _dataB0?.ReleaseRef();
        _dataB0 = null;
        base.Destruct();
    }

    /// <summary>vt+0x58 005324D0 (raw).</summary>
    public override void Open()
    {
        if (_stateC0 != 0 || View48 is null) return;
        _stateC0 = 2;
        base.Open();
    }

    /// <summary>vt+0x5C 00532500 (raw): its parts forget the item.</summary>
    public override void Close()
    {
        if (_stateC0 == 0) return;
        _stateC0 = 0;
        base.Close();
        Forget();
    }

    private void Forget()
    {
        _titleC4!.Forget();
        _attributesCC!.Forget();
        _specialsD0!.Forget();
        _optionsD4!.Forget();
        _descriptionD8!.Forget();
    }

    /// <summary>vt+0x68 005325E0(id) (RET 4; raw): 1 closes it.</summary>
    public override bool OnAction(int id)
    {
        if (id != 1) return base.OnAction(id);
        Close();
        return true;
    }

    /// <summary>vt+0x94 ItemExaminationPanel_RebuildInformationRows 00532640 (decompile). Reported: it is open (line 0xDD), no client (0xEC), no sclient (0xEE). Not as in retail: what is still in it from an item that was put into it and
    /// never shown goes first; retail shows both.</summary>
    protected override bool Fill()
    {
        if (_stateC0 != 0)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B78784, File, 0xDD);
            return false;
        }
        if (_dataB0 is not { } data || data.Items54.FindItem(SlotAC, false) is not { } item || item.Id00 is uint.MaxValue or uint.MaxValue - 1) return false;
        if (Client40 is not { } client)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B76408, File, 0xEC);
            return false;
        }
        if (client.GetSClient() is not { } sclient)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B78774, File, 0xEE);
            return false;
        }
        Forget();
        var router = new EnbItemPropertyRouter(_titleC4!, _attributesCC!, _specialsD0!, _optionsD4!, _descriptionD8!);
        new EnbItemPropertyBuilder(sclient, item, data, SlotAC).Enumerate(ref router);
        _attributesCC!.Build();
        _specialsD0!.Build();
        _optionsD4!.Build();
        return true;
    }
}
