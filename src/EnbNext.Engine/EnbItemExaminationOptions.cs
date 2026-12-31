using System.Numerics;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>What the player can switch on about an item (0x80 bytes, vtables 00AEE59C and 00AEE58C over the column; ui_item_examination_options.cpp): a frame with a title and a switch for each. Without any there is no frame.</summary>
public sealed unsafe class EnbItemExaminationOptions : EnbDynamicColumn
{
    /// <summary>+0x64: not counted.</summary>
    private readonly IEnbGadgetCollection _collection64;
    /// <summary>+0x68.</summary>
    private EnbItemPropertyList _properties68;
    /// <summary>+0x78, +0x7C, counted: the frame and the lines in it.</summary>
    private EnbDynamicBackground? _frame78;
    private EnbDynamicColumn? _lines7C;

    /// <summary>+0x7C.</summary>
    public EnbDynamicColumn Lines7C => _lines7C!;

    /// <summary>005352D0(collection) (RET 4).</summary>
    public EnbItemExaminationOptions(IEnbGadgetCollection collection) : base(GrowX | Bottom)
    {
        _collection64 = collection;
        _properties68.Construct();
        _frame78 = new EnbDynamicBackground("ITEM_EXAMINATION_OPTIONS"u8, GrowX);
        var column = new EnbDynamicColumn(GrowX | GrowY);
        var title = EnbDynamicText.Make("OPTIONS_IEI00\0"u8, "Options\0"u8, 0);
        column.Append(title);
        title?.ReleaseRef();
        _lines7C = new EnbDynamicColumn(GrowX | GrowY);
        column.Append(_lines7C);
        _frame78.SetContents(column);
        column.ReleaseRef();
    }

    /// <summary>005357B0 -&gt; 005357E0.</summary>
    protected override void Destruct()
    {
        _lines7C!.Clear(true);
        Clear(true);
        _properties68.Destruct();
        _lines7C.ReleaseRef();
        _lines7C = null;
        _frame78!.ReleaseRef();
        _frame78 = null;
        base.Destruct();
    }

    /// <summary>00535970.</summary>
    public void Take(EnbItemProperty* property) => _properties68.Add(property);

    /// <summary>00535A10.</summary>
    public void Build()
    {
        Clear(false);
        if (_properties68.Count == 0) return;
        Append(_frame78);
        _properties68.Sort();
        for (int i = 0; i < _properties68.Count; i++)
        {
            var line = new EnbItemOptionLine(_properties68[i], _collection64);
            _lines7C!.Append(line);
            line.ReleaseRef();
        }
    }

    /// <summary>00535BF0.</summary>
    public void Forget()
    {
        _lines7C!.Clear(true);
        Clear(false);
        _properties68.Clear();
    }
}

/// <summary>One of them (0x74 bytes, vtables 00AEE618 and 00AEE608; ui_item_examination_options.cpp): the switch, its name and the gadget for its tooltip.</summary>
public sealed unsafe class EnbItemOptionLine : EnbDynamicRow
{
    private static readonly string[] s_pictures = ["if_check_off.tga", "if_check_on.tga"];

    /// <summary>+0x64, counted.</summary>
    private EnbItemProperty* _option64;
    /// <summary>+0x68: not counted.</summary>
    private readonly IEnbGadgetCollection _collection68;
    /// <summary>+0x70, counted.</summary>
    private EnbDynamicToggle? _toggle70;

    /// <summary>+0x64.</summary>
    public EnbItemProperty* Option64 => _option64;
    /// <summary>+0x6C.</summary>
    public EnbDynamicAreaGadget? Gadget6C { get; private set; }
    /// <summary>+0x70.</summary>
    public EnbDynamicToggle? Toggle70 => _toggle70;

    /// <summary>00535CB0(option, collection) (RET 8; decompile): the switch is 16 by 16 (00BE5A80) in a room of 24 (00BE5A78).</summary>
    public EnbItemOptionLine(EnbItemProperty* option, IEnbGadgetCollection collection) : base(GrowX | GrowY)
    {
        option->Counted.RefCount++;
        _option64 = option;
        _collection68 = collection;
        _toggle70 = EnbDynamicToggle.Make(s_pictures, new Vector2(16f, 16f), collection, 0);
        if (_toggle70 is not null)
        {
            _toggle70.SetLeastSize(new Vector2(24f, 0f));
            _toggle70.SetState(EnbItemProperty.IsOn(option) ? 1 : 0);
            EnbSignalMap.Game.Connect<EnbToggleEvent>(_toggle70.Key, this, OnToggle);
            Append(_toggle70);
        }
        var name = EnbDynamicText.Make("OPTION00_IEI00\0"u8, EnbItemExaminationWindow.TextOf(ref option->Text), GrowX | Left);
        Append(name);
        name?.ReleaseRef();
        EnbHeapString text;
        EnbItemProperty.GetTooltip(option, &text);
        if (text.Length != 0)
        {
            Gadget6C = new EnbDynamicAreaGadget(this);
            Gadget6C.SetTooltip(EnbItemExaminationWindow.TextOf(ref text));
            Gadget6C.SetName("ItemOptionObject\0"u8);
            collection.AddGadget(Gadget6C, collection.NewId(), -1);
        }
        text.Destruct();
    }

    /// <summary>005362C0 -&gt; 005362F0.</summary>
    protected override void Destruct()
    {
        if (_toggle70 is not null) EnbSignalMap.Game.Disconnect<EnbToggleEvent>(_toggle70.Key, this, OnToggle);
        if (Gadget6C is { } gadget)
        {
            _collection68.RemoveGadget(gadget);
            if ((gadget.Flags2C & 0x200) == 0) EnbGadget.Destroy(gadget);
            Gadget6C = null;
        }
        Clear(true);
        _toggle70?.ReleaseRef();
        _toggle70 = null;
        EnbItemProperty.Release(_option64);
        _option64 = null;
        base.Destruct();
    }

    /// <summary>00536450(event) (RET 4; decompile): the switch was used: the server is asked. (Retail reports an event and an option that are none, lines 0xAF and 0xB0; both are always there.)</summary>
    private static void OnToggle(object target, ref EnbToggleEvent e, nuint key, object? sender) => EnbItemProperty.SetOn(((EnbItemOptionLine)target)._option64, e.State00 != 0);
}
