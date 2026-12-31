using System.Numerics;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>A line of a combo box, and the text that stands in it while it is closed (0x7C bytes, vtable 00AF097C; made in line in 005790C0): a text on a bone of the box's model, bright when the mouse is on it or it is
/// the chosen one. The text is the gadget's own object and a part of the model. Type: +0x7C.</summary>
public sealed unsafe class EnbComboLineGadget : EnbWindowPartGadget
{
    /// <summary>+0x60: the mouse was on it when it was asked last.</summary>
    public bool UnderMouse60 { get; private set; }
    /// <summary>+0x61: it is the chosen one.</summary>
    public bool Chosen61;
    /// <summary>+0x68: its text; the gadget's object (+0x30) is the same and has the one count.</summary>
    public EnbInterfaceTextElementRenderObj Text68 { get; private set; } = null!;
    /// <summary>+0x6C: the model of the box.</summary>
    private readonly EnbBridgeInterfaceMesh _mesh6C;
    /// <summary>+0x70: how wide it is.</summary>
    public readonly int Width70;
    /// <summary>+0x74: the bone it stands on.</summary>
    public readonly int Bone74;
    /// <summary>+0x78: it is not bright for being the chosen one.</summary>
    public bool IsCommand78;

    /// <summary>In line in 005790C0 (00675120): the layer comes with the view.</summary>
    internal EnbComboLineGadget(EnbBridgeInterfaceMesh mesh, string bone, int width) : base(null, 5)
    {
        (_mesh6C, Width70) = (mesh, width);
        Bone74 = mesh.Model1C!.GetBoneIndex(bone);
        MakeText();
    }

    /// <summary>In line in 005790C0 (00675050): with the layer (+0x64 keeps where it is; nothing reads that).</summary>
    internal EnbComboLineGadget(EnbBridgeInterfaceMesh mesh, string bone, int width, in EnbRenderLayer layer) : base(null, in layer, 5)
    {
        (_mesh6C, Width70) = (mesh, width);
        Bone74 = mesh.Model1C!.GetBoneIndex(bone);
        MakeText();
    }

    /// <summary>00578350 (raw): the text in the style "Combobox_Default" on its bone; it does not flash (the flag 0x400), takes no mouse of its own (+0x4E4) and is cut to the width and to its height on both sides.</summary>
    private void MakeText()
    {
        Text68 = new EnbInterfaceTextElementRenderObj("Combobox_Default\0"u8, null, null);
        Object30 = Text68;
        Flags2C |= 0x400;
        _mesh6C.Model1C!.AddSubObjectToBone(Text68, Bone74);
        EnbRenderObjFunctions.SetPatched(_mesh6C.Model1C, false);
        var place = PlaceOf(Text68);
        float height = Text68.GetBoundingBox().Extent.Y;
        Text68.Byte4E4 = 0;
        int bottom = (int)EnbX87.Ftol(place.Y - height);
        int right = (int)EnbX87.Ftol(EnbX87.AddI32(Width70, place.X));
        int top = (int)EnbX87.Ftol(height + place.Y);
        Text68.SetScreenBounds((int)EnbX87.Ftol(place.X), top, right, bottom);
    }

    // 00941E60.
    private static Vector3 PlaceOf(EnbRenderObjClass robj)
    {
        robj.ValidateTransform();
        return new Vector3(robj.Transform.M14, robj.Transform.M24, robj.Transform.M34);
    }

    /// <summary>vt+0x30 00578490(x, y) (RET 8; raw): from its bone to its width, and 0.9 of its height up and down; whole steps of the 640 x 480 screen. Not while it is hidden, in no scene or off. The colour goes with the
    /// answer: bright under the mouse, for the chosen one, and always for "-send to:-", the head of the channels.</summary>
    public override bool HitTest(float x, float y)
    {
        if (Object30 is not { } robj || robj.IsHidden() || robj.PeekScene() is null || !IsEnabled()) return false;
        var place = PlaceOf(Text68);
        float height = Text68.GetBoundingBox().Extent.Y * 0.9f;
        int across = (int)EnbX87.Ftol(x * 640f - 320f);
        int up = (int)EnbX87.Ftol(-(y * 480f - 240f));
        UnderMouse60 = across >= place.X && !(across > EnbX87.AddI32(Width70, place.X)) && up >= place.Y - height && !(up > place.Y + height);
        bool bright = UnderMouse60 || (Chosen61 && !IsCommand78) || Text68.Text.Text.SequenceEqual("-send to:-"u8);
        Text68.SetActiveColour(bright);
        return UnderMouse60;
    }
}

/// <summary>A combo box: a text with an arrow beside it, and a list to choose from that slides out below it, with a scroll bar when it is longer than the box (0x118 bytes, vtable 00AF0A58, constructors 005786C0 and 005789E0;
/// ui_combobox.cpp: "raw" stands where it was read). It hangs on a bone of its owner's model, with the owner's layer when <see cref="EnbInterfaceWindow.JoinWindow"/> says so. One is open at a time (<see cref="Active"/>). The
/// owner hears of it over its vt+0x68 (<see cref="EnbInterfaceWindow.OnAction"/>): one id when something was chosen, one when the list begins to open and when it is shut. <para>As a menu (<see cref="SetMenu"/>) it has no arrow,
/// and a click beside it shuts it.</para> Type: +0x115.</summary>
public sealed unsafe class EnbComboBox : EnbInterfaceWindow, IEnbOwnSmallMenu
{
    /// <summary>00B7E428: ui_combobox.cpp.</summary>
    private const uint File = 0x00B7E428;

    private static ReadOnlySpan<byte> LayoutFile => "fc_combobox.ini\0"u8;
    private static readonly delegate*<EnbHeapString*, EnbHeapString*, void> CopyText = &Copy;
    private static readonly delegate*<EnbHeapString*, void> DestructText = &Destruct;

    /// <summary>+0xC8.</summary>
    public enum Way
    {
        /// <summary>Only the text is there.</summary>
        Shut = 0,
        /// <summary>The list slides out.</summary>
        Opens = 1,
        /// <summary>It slides back.</summary>
        Shuts = 2,
        /// <summary>All of it is there.</summary>
        Open = 3,
    }

    /// <summary>00BE5BC4: the one whose list is there.</summary>
    public static EnbComboBox? Active { get; private set; }

    /// <summary>+0x84: its model.</summary>
    public EnbBridgeInterfaceMesh Mesh84 { get; private set; } = null!;
    /// <summary>+0x88, +0x8C: the bone of its owner's model it hangs on; the model is not counted.</summary>
    private readonly int _bone88;
    private readonly EnbRenderObjClass _parent8C;
    /// <summary>+0x90: the model's name; none: "Combo00".</summary>
    private readonly string _name90;
    /// <summary>+0xA0: the two movements of the model: entry 0 how wide it is, entry 1 how far the list is out.</summary>
    private EnbHAnimComboClass _combo00A0 = null!;
    /// <summary>+0xA4, +0xA8, counted.</summary>
    private EnbHAnimClass? _wideA4, _outA8;
    /// <summary>+0xB0: how wide it is, a frame of the first movement ("Combo01" has four for each).</summary>
    private readonly int _widthB0;
    /// <summary>+0xB4: how many lines it has at most; +0xB8: how many of them are used.</summary>
    private readonly int _mostB4;
    public int LinesB8 { get; private set; }
    /// <summary>+0xBC: the window that has it, not counted.</summary>
    private readonly EnbInterfaceWindow _ownerBC;
    /// <summary>+0xC0: the owner's id for a new choice; +0xC4: for the list, when it begins to open and when it is shut.</summary>
    private readonly int _choiceC0, _listC4;
    /// <summary>+0xC8.</summary>
    public Way StateC8 { get; private set; }
    /// <summary>+0xCC: how far it is out, in lines; the frame of the second movement.</summary>
    public float OutCC { get; private set; }
    /// <summary>+0xD0: the arrow, +0xD4 the text beside it, +0xD8 the scroll bar.</summary>
    public EnbUiButtonGadget ArrowD0 { get; private set; } = null!;
    public EnbComboLineGadget TitleD4 { get; private set; } = null!;
    public EnbSliderGadget SliderD8 { get; private set; } = null!;
    /// <summary>+0xDC: what stands in the first line.</summary>
    public int FirstDC { get; private set; }
    /// <summary>+0xE0: what is chosen.</summary>
    public int SelectedE0 { get; private set; }
    /// <summary>+0xE4: what there is to choose from.</summary>
    private EnbHeapVector<EnbHeapString> _textsE4;
    /// <summary>+0xF4: the lines.</summary>
    private readonly EnbStdVector<EnbComboLineGadget> _linesF4 = new();
    /// <summary>+0x104: a text that stands there whatever is chosen; none: the choice does.</summary>
    private EnbHeapString _title104;
    /// <summary>+0x114: it is a menu.</summary>
    public bool IsMenu114 { get; private set; }

    /// <summary>How many there are to choose from.</summary>
    public int Count => _textsE4.Count;
    /// <summary>The line at that place of the list.</summary>
    public EnbComboLineGadget GetLine(int place) => _linesF4[place];

    /// <summary>005789E0(client, model, bone, id of a choice, id of the list, width, most lines, name of its model) (thunk 0040B65E, RET 0x24): in no view yet. A bone the model does not have is asserted ("AttachBone"
    /// 00B7E418, line 0x136), and it hangs on the model's root.</summary>
    public EnbComboBox(EnbInterfaceWindow owner, IEnbInterfaceClient? client, EnbRenderObjClass parent, string bone, int choice, int list, int width, int lines, string? name) : base(client, 0x118)
    {
        (_ownerBC, _parent8C, _choiceC0, _listC4, _widthB0, _mostB4, _name90) = (owner, parent, choice, list, width, lines, name ?? "");
        Begin();
        _bone88 = parent.GetBoneIndex(bone);
        var none = new EnbRenderLayer();
        Make(in none, false);
    }

    /// <summary>ConstructComboBoxController 005786C0(layer, model, bone, ids, width, most lines, name of its model) (thunk 00404F8E, RET 0x24): in the owner's view, and open. The view steps it when the owner attaches it.</summary>
    public EnbComboBox(EnbInterfaceWindow owner, in EnbRenderLayer layer, EnbRenderObjClass parent, string bone, int choice, int list, int width, int lines, string? name) : base(owner.View48, layer.Scene1C, 0x118)
    {
        (_ownerBC, _parent8C, _choiceC0, _listC4, _widthB0, _mostB4, _name90) = (owner, parent, choice, list, width, lines, name ?? "");
        Begin();
        _bone88 = parent.GetBoneIndex(bone);
        Make(in layer, true);
        OpenBase();
    }

    private void Begin()
    {
        _textsE4.Construct();
        _title104.Construct();
    }

    /// <summary>005790C0(without a layer) (thunk 0040C748, RET 4; raw): the model with its two movements, hung on the owner's; the lines on "TBONE01" and on, as wide as from there to "TEXTFIELD01", hidden and off; the arrow
    /// "ARROWBOX00"; the text on "TEXTFIELD00", up to "TEXTFIELD02"; the scroll bar. Not as in retail: a model without "DROP_DOWN00" (retail reads through the null) is reported by that name, without a line of retail's (0).</summary>
    private void Make(in EnbRenderLayer layer, bool hasLayer)
    {
        _combo00A0 = new EnbHAnimComboClass(2);
        EnbInterfaceLayoutMap.Instance!.Load(EnbClientGameObject.Files!, LayoutFile);
        var assets = EnbW3DAssetManager.Instance!;
        int framesForOne = 1;
        string name = _name90.Length == 0 ? "Combo00" : _name90;
        Mesh84 = new EnbBridgeInterfaceMesh(name, 1);
        _wideA4 = assets.GetHAnim($"{name}.{name}-1");
        _outA8 = assets.GetHAnim($"{name}.{name}-2");
        if (_name90 == "Combo01") framesForOne = 4;
        var model = Mesh84.Model1C!;
        model.SetStaticSortLevel(4);
        _combo00A0.SetAnim(0, _wideA4);
        _combo00A0.SetAnim(1, _outA8);
        _combo00A0.SetWeight(0, 1f);
        _combo00A0.SetWeight(1, 1f);
        _combo00A0.SetFrame(0, _widthB0 * framesForOne);
        model.SetAnimation(_combo00A0);
        if (FindList() is { } list)
        {
            list.SetStaticSortLevel(4);
            list.SetHidden(true);
            list.ReleaseRef();
        }
        if (_bone88 == 0) EnbRetailReport.ReportAssertionFailure(0x00B7E418, File, 0x136);
        _parent8C.AddSubObjectToBone(model, _bone88);
        int end = AcrossOf("TEXTFIELD01");
        for (int i = 0; i < _mostB4; i++)
        {
            string bone = $"TBONE{i + 1:00}";
            int width = end - AcrossOf(bone);
            var line = hasLayer ? new EnbComboLineGadget(Mesh84, bone, width, in layer) : new EnbComboLineGadget(Mesh84, bone, width);
            line.SetSort(-3);
            line.SetEnabled(false);
            line.SetHidden(true);
            Gadgets64.Add(line, i + 3, View48);
            _linesF4.PushBack(line);
        }
        ArrowD0 = hasLayer ? new EnbUiButtonGadget(Mesh84, "ARROWBOX00", in layer, 5, 3) : new EnbUiButtonGadget(Mesh84, "ARROWBOX00", 5, 3);
        ArrowD0.SetSort(-2);
        EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(ArrowD0.Object30, false);
        Gadgets64.Add(ArrowD0, 1, View48);
        int start = AcrossOf("TEXTFIELD00");
        int room = AcrossOf("TEXTFIELD02") - start;
        TitleD4 = hasLayer ? new EnbComboLineGadget(Mesh84, "TEXTFIELD00", room, in layer) : new EnbComboLineGadget(Mesh84, "TEXTFIELD00", room);
        TitleD4.SetSort(-1);
        TitleD4.Object30!.SetStaticSortLevel(5);
        Gadgets64.Add(TitleD4, 1, View48);
        SliderD8 = hasLayer ? new EnbSliderGadget(false, in layer) : new EnbSliderGadget(false);
        SliderD8.SetSort(-2);
        Gadgets64.Add(SliderD8, 2, View48);
        SelectedE0 = 0;
    }

    // 005B9210 and __ftol: how far to the right the bone is.
    private int AcrossOf(string bone) => (int)EnbX87.Ftol(Mesh84.Model1C!.GetBoneTransform(bone).M14);

    // 005B8B40("DROP_DOWN00"), counted.
    private EnbRenderObjClass? FindList()
    {
        var list = Mesh84.FindSubObject("DROP_DOWN00");
        if (list is null) EnbRetailReport.ReportFailIfTriggered(0x00B7E45C, File, 0);
        return list;
    }

    /// <summary>vt+0 005789B0 -&gt; 00578D50 (raw at its start): closed, the texts, off its owner's model (all that hangs on that bone goes), the scroll bar, the lines from the last on, the text and the arrow, the movements, the
    /// model. Not as in retail: it is no longer the open one (retail leaves its address in 00BE5BC4, and the next one that opens reads the freed block).</summary>
    protected override void Destruct()
    {
        if (Active == this) Active = null;
        EnbOwnSmallMenus.Closed(this);
        CloseBase();
        _textsE4.Clear(DestructText);
        FirstDC = 0;
        SelectedE0 = 0;
        ShowLines();
        LinesB8 = 0;
        _parent8C.RemoveSubObjectsFromBone(_bone88);
        SliderD8.Attach(null, false, 0);
        Gadgets64.Remove(SliderD8);
        while (_linesF4.Count != 0)
        {
            Gadgets64.Remove(_linesF4[_linesF4.Count - 1]);
            _linesF4.Erase(_linesF4.Count - 1, _linesF4.Count);
        }
        Gadgets64.Remove(ArrowD0);
        Gadgets64.Remove(TitleD4);
        _wideA4?.ReleaseRef();
        _wideA4 = null;
        _outA8?.ReleaseRef();
        _outA8 = null;
        _combo00A0.Destroy();
        Mesh84.Destroy();
        EnbInterfaceLayoutMap.Instance?.Release(EnbClientGameObject.Files!, LayoutFile);
        _title104.Destruct();
        _linesF4.Tidy();
        _textsE4.Destruct(DestructText);
        base.Destruct();
    }

    /// <summary>vt+0x60 00579DC0 (raw): the list moves. A menu that is open shuts when a mouse button is down and the mouse is neither on its text nor on one of its lines.</summary>
    public override void Step()
    {
        Move();
        if (!IsMenu114 || StateC8 != Way.Open) return;
        EnbOwnClassicLayout.GetMouse(this, out float x, out float y);
        if (TitleD4.HitTest(x, y)) return;
        for (int i = 0; i < LinesB8; i++) if (_linesF4[i].HitTest(x, y)) return;
        if (!EnbInputHandlers.KeyboardQuery(1, 0) && !EnbInputHandlers.KeyboardQuery(2, 0)) return;
        ShutOther();
        Toggle();
    }

    EnbInterfaceWindow IEnbOwnSmallMenu.Window => this;
    // A press beside it shuts it in retail too, and goes on: from one menu of the chat to the next it is one click.
    bool IEnbOwnSmallMenu.Has(float x, float y) => true;

    bool IEnbOwnSmallMenu.Dismiss()
    {
        if (StateC8 is not (Way.Open or Way.Opens)) return false;
        Toggle();
        return true;
    }

    /// <summary>vt+0x68 0057A060(id) (RET 4; raw): 1 the text or the arrow: the list opens or shuts. 2 the scroll bar: other lines. 3 and more a line: that is chosen, the owner hears it, and the list shuts. Never used up.</summary>
    public override bool OnAction(int id)
    {
        if (id == 2)
        {
            FirstDC = (int)EnbX87.Ftol(SliderD8.Value_D4);
            ShowLines();
            return false;
        }
        if (id < 1) return false;
        if (id != 1) Select(FirstDC - 3 + id);
        ShutOther();
        Toggle();
        return false;
    }

    // In line in 00579DC0 and 0057A060: a list that is away, or on its way back, comes when there is something to choose; one that is there, or on its way, goes.
    private void Toggle()
    {
        switch (StateC8)
        {
            case Way.Shut:
                if (Count == 0) return;
                ShowSelected();
                ShowLines();
                StateC8 = Way.Opens;
                break;
            case Way.Shuts:
                StateC8 = Way.Opens;
                break;
            case Way.Opens:
            case Way.Open:
                StateC8 = Way.Shuts;
                break;
        }
    }

    // In line in both too: only one at a time.
    private void ShutOther()
    {
        if (Active is null || Active == this) return;
        Active.Shut();
        Active = null;
    }

    private bool NeedsSlider => LinesB8 < Count;

    /// <summary>0057A330 (thunk 0040ED13; raw), once a frame: fifty lines a second. With the first of them the list is there, the owner hears it, and the scroll bar comes when there is more than the lines hold; for that the
    /// window closes and opens again. Shut again: the list, the first line and the bar away, and the owner hears it. (A box without lines, which nobody makes, has no first one to hide; retail reads through the null.)</summary>
    private void Move()
    {
        if (StateC8 is Way.Open or Way.Shut) return;
        var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
        float lines = EnbX87.MulU32(dx8.TextureClock - dx8.PreviousTextureClock, 0.001f) * 50f;
        var list = FindList();
        if (StateC8 == Way.Opens)
        {
            if (list is not null && list.IsHidden())
            {
                Active = this;
                if (IsMenu114) EnbOwnSmallMenus.Opened(this);
                _ownerBC.OnAction(_listC4);
                Close();
                list.SetHidden(false);
                if (NeedsSlider)
                {
                    PlaceSlider();
                    SliderD8.Layout(false);
                    SliderD8.SetValue((uint)FirstDC, false);
                }
                ShowSelected();
                Open();
            }
            OutCC = lines + OutCC;
            if (!(OutCC < LinesB8))
            {
                OutCC = LinesB8;
                StateC8 = Way.Open;
                Close();
                ShowSelected();
                if (NeedsSlider)
                {
                    SliderD8.Detach();
                    PlaceSlider();
                    SliderD8.SetValue((uint)FirstDC, false);
                }
                Open();
            }
            MoveModel();
        }
        else
        {
            OutCC -= lines;
            if (OutCC < 0f)
            {
                OutCC = 0f;
                StateC8 = Way.Shut;
                list?.SetHidden(true);
                if (_linesF4.Count != 0)
                {
                    _linesF4[0].SetEnabled(false);
                    _linesF4[0].SetHidden(true);
                }
                Active = null;
                EnbOwnSmallMenus.Closed(this);
                if (NeedsSlider)
                {
                    Close();
                    SliderD8.Detach();
                    SliderD8.SetEnabled(false);
                    Open();
                }
            }
            MoveModel();
            if (StateC8 == Way.Shut) _ownerBC.OnAction(_listC4);
        }
        list?.ReleaseRef();
    }

    // The bar on the model: one value for each line more than there is room for, and it is on.
    private void PlaceSlider()
    {
        SliderD8.Attach(Mesh84.Model1C, false, 0);
        SliderD8.SetRange((uint)(Count - LinesB8 + 1), 1f, true);
        SliderD8.SetEnabled(true);
    }

    private void MoveModel()
    {
        ShowLines();
        _combo00A0.SetFrame(1, OutCC);
        Mesh84.Model1C!.UpdateSubObjectTransforms();
        if (NeedsSlider && SliderD8.IsEnabled()) SliderD8.Layout(false);
    }

    /// <summary>0057AAB0 (thunk 0040C77F; raw): each used line: the text at its place, with the chosen one marked; hidden and off while the list is not so far out, or when there is no such text.</summary>
    private void ShowLines()
    {
        for (int i = 0; i < LinesB8; i++)
        {
            var line = _linesF4[i];
            bool hidden = (line.Flags5C & 4) != 0;
            if (i > OutCC || OutCC == 0f || (uint)(i + FirstDC) >= (uint)Count)
            {
                if (!hidden)
                {
                    line.SetEnabled(false);
                    line.SetHidden(true);
                }
                line.Text68.SetTextWidgetText(" \0"u8, 0);
                continue;
            }
            if (hidden)
            {
                line.SetEnabled(true);
                line.SetHidden(false);
            }
            line.Text68.SetTextWidgetText(GetText(i + FirstDC), 0);
            line.Chosen61 = i + FirstDC == SelectedE0;
        }
    }

    /// <summary>A text of the list, a C text; past its end an empty one (00BDA908). It is good until the list changes.</summary>
    public ReadOnlySpan<byte> GetText(int index)
    {
        if ((uint)index >= (uint)Count) return "\0"u8;
        ref var text = ref _textsE4[index];
        return new ReadOnlySpan<byte>(text.CStr(), (int)text.Length + 1);
    }

    // In line wherever something is chosen: the text shows it, unless it has one of its own.
    private void ShowChoice()
    {
        if (_title104.Length == 0) TitleD4.Text68.SetTextWidgetText(GetText(SelectedE0), 0);
    }

    /// <summary>ComboBoxSetSelectedIndex 0057AC70(index) (thunk 0040E449, RET 4; raw at its start): that one is chosen, or the last one past the end; the owner hears it.</summary>
    public void Select(int index)
    {
        SelectedE0 = index < Count ? index : Count - 1;
        ShowChoice();
        _ownerBC.OnAction(_choiceC0);
    }

    /// <summary>ComboBoxSelectItemByText 0057AD50(text) (thunk 004160C7, RET 4; decompile): the first one that begins so is chosen, without one the first of all. The owner does not hear it.</summary>
    public void SelectText(ReadOnlySpan<byte> text)
    {
        text = text[..LengthOf(text)];
        SelectedE0 = 0;
        for (int i = 0; i < Count; i++)
        {
            if (!_textsE4[i].Span.StartsWith(text)) continue;
            SelectedE0 = i;
            break;
        }
        ShowChoice();
    }

    /// <summary>ComboBoxAddItem 0057B000(text) (thunk 004020A4, RET 4; decompile): one more to choose from. The first one is chosen at once; the owner does not hear it.</summary>
    public void Add(ReadOnlySpan<byte> text)
    {
        LinesB8 = Math.Min(LinesB8 + 1, _mostB4);
        EnbHeapString copy = default;
        copy.Construct();
        fixed (byte* characters = text) copy.Assign(characters, (uint)LengthOf(text));
        _textsE4.Append(&copy, CopyText, DestructText);
        copy.Destruct();
        if (Count != 1) return;
        SelectedE0 = 0;
        ShowChoice();
    }

    /// <summary>ComboBoxPopulateFromStringTable 0057B1D0(texts) (thunk 00414B73, RET 4): all of a table of client.exe; here the texts stand one behind the other, each with its 0.</summary>
    public void AddAll(ReadOnlySpan<byte> texts)
    {
        while (!texts.IsEmpty)
        {
            int length = LengthOf(texts);
            Add(texts[..length]);
            texts = length < texts.Length ? texts[(length + 1)..] : default;
        }
    }

    /// <summary>0057B210 (thunk 004176ED; decompile): nothing to choose from any more. The text stays until something is added.</summary>
    public void Clear()
    {
        _textsE4.Clear(DestructText);
        FirstDC = 0;
        SelectedE0 = 0;
        ShowLines();
        LinesB8 = 0;
    }

    /// <summary>0057B2F0 (thunk 00414E9D; decompile; in line three times): the chosen one stands in the first line, as far as the list goes; without a scroll bar that works the first one does.</summary>
    private void ShowSelected()
        => FirstDC = NeedsSlider && SliderD8.IsEnabled() ? (int)Math.Min((uint)SelectedE0, (uint)(Count - LinesB8)) : 0;

    /// <summary>0057B3C0(on) (thunk 0040DEBD, RET 4; decompile): the arrow and the text can be used or not; the list is shut.</summary>
    public void SetEnabled(bool on)
    {
        ArrowD0.SetEnabled(on);
        TitleD4.SetEnabled(on);
        Shut();
    }

    /// <summary>0057B440 (thunk 0040A17D; decompile): shut at once, if it is not already.</summary>
    public void Shut()
    {
        if (StateC8 == Way.Shut) return;
        StateC8 = Way.Shuts;
        OutCC = -1f;
        Move();
    }

    /// <summary>0057B480(text) (thunk 004045B1, RET 4; decompile): a text that stands there whatever is chosen, with the tooltip of that name (section "UI_COMBO_BOX").</summary>
    public void SetTitle(ReadOnlySpan<byte> text)
    {
        int length = LengthOf(text);
        fixed (byte* characters = text) _title104.Assign(characters, (uint)length);
        var title = new ReadOnlySpan<byte>(_title104.CStr(), length + 1);
        TitleD4.Text68.SetTextWidgetText(title, 0);
        TitleD4.SetLocalizedTooltip("UI_COMBO_BOX\0"u8, title);
    }

    /// <summary>0057B570(on) (thunk 00415069, RET 4; decompile): a menu, without the arrow.</summary>
    public void SetMenu(bool on)
    {
        IsMenu114 = on;
        ArrowD0.SetEnabled(!on);
        ArrowD0.SetHidden(on);
    }

    /// <summary>0057B5C0(from, to) (thunk 00410C62, RET 8; raw): these lines, the last one not among them, are not bright for being chosen.</summary>
    public void SetCommands(int from, int to)
    {
        to = Math.Min(to, LinesB8);
        for (int i = Math.Max(from, 0); i < to; i++) _linesF4[i].IsCommand78 = true;
    }

    // Up to the text's 0, or all of it.
    private static int LengthOf(ReadOnlySpan<byte> text) => text.IndexOf((byte)0) is var end && end < 0 ? text.Length : end;

    private static void Copy(EnbHeapString* to, EnbHeapString* from)
    {
        *to = default;
        to->ConstructCopy(in *from);
    }

    private static void Destruct(EnbHeapString* text) => text->Destruct();
}
