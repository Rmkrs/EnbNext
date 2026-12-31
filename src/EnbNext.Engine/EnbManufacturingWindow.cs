using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The terminal of the manufacturing (0xBC4 bytes, vtable 00AF2D4C, model TSM01A; ui_manu.cpp, 005AF9D0..005B7370, decompile i270E; "raw" stands where it was read): the player chooses what he makes in three steps of pictures (the kind, the
/// category, the subcategory), then one of the formulas he knows, or one of those he tried last, and the server makes it. Ten check boxes hold back the tech levels he does not want to see. Type: base +0xAC, +0xBC4.</summary>
public sealed unsafe class EnbManufacturingWindow : EnbMeshWindow
{
    /// <summary>00B81988: ui_manu.cpp.</summary>
    private const uint File = 0x00B81988;

    /// <summary>The buttons of 00B81850 by their places; the event of each is one more.</summary>
    private const int Exit = 0, Step0 = 1, Recent = 4, Go = 5;
    public const int Steps = 3, Lines = 10, TechLevels = 9;
    private const int FirstLine = 8, FirstChoice = 0x12, FirstLevelOn = 0x21, FirstLevelOff = 0x2B, Bar = 0x35;
    /// <summary>The texts of the window, 00B81868.</summary>
    private const int GoText = 0, CostText = 1, RangeText = 2, ExpectedText = 3, ResultText = 4;
    /// <summary>What the packet of the lab says: 0 all away, 2 make it.</summary>
    private const int Nothing = 0, Make = 2;
    /// <summary><see cref="WaitsBA4"/>.</summary>
    private const int ForNothing = 0, ForComponents = 1, ForResult = 2;
    /// <summary>"Validity" of the lab: it can begin.</summary>
    private const int CanBegin = 0xD;
    /// <summary>Nothing chosen; nothing that could be (+0xB80).</summary>
    private const int None = -1, NothingThere = -2;
    /// <summary>00B8183C: so many changes of the tech levels are taken; every 5 seconds (00BE5C20, set at the start of the program by 005AF9D0) one more.</summary>
    private const uint MostRequests = 9;
    private const long RequestPause = 5 * 1000;
    /// <summary>00AF2D18: so long nothing moves after the player has begun.</summary>
    private const float Pause = 1f;
    /// <summary>+0x2FC of a text that cannot be pressed.</summary>
    private const float Dim = 0.33f;

    private static ReadOnlySpan<byte> LayoutFile => "FA_TSM01A.INI\0"u8;

    /// <summary>+0xAC: the view it is in, as the station.</summary>
    private readonly IEnbStationTerminals? _stationAC;
    /// <summary>+0xB0: the scroll bar.</summary>
    public EnbSliderGadget? SliderB0 { get; private set; }
    /// <summary>+0xB4: the components; +0xB8: what comes out; +0xBC: what is changed. Counted.</summary>
    public EnbPartsInventoryWindow? ComponentsB4 { get; private set; }
    public EnbPartsInventoryWindow? TargetB8 { get; private set; }
    public EnbPartsInventoryWindow? OverrideBC { get; private set; }
    /// <summary>+0xC0: the choices of each step; +0x110: the frames of what was chosen, counted.</summary>
    private readonly EnbManufacturingChoices?[] _choicesC0 = new EnbManufacturingChoices?[Steps];
    private readonly EnbRenderObjClass?[] _frames110 = new EnbRenderObjClass?[Steps];
    /// <summary>+0xD0: close, what was chosen in each step, the last ones, make it; +0xE8: the lines.</summary>
    private readonly EnbUiButtonGadget?[] _buttonsD0 = new EnbUiButtonGadget?[6], _linesE8 = new EnbUiButtonGadget?[Lines];
    /// <summary>+0x11C, in turn: the check box of each tech level and the last one for all of them; its twin, which is never shown.</summary>
    private readonly EnbCheckGadget?[] _levels11C = new EnbCheckGadget?[TechLevels + 1], _twins120 = new EnbCheckGadget?[TechLevels + 1];
    /// <summary>+0x16C: the texts of the lines; +0x194: a second one beside each, always empty. Counted.</summary>
    private readonly EnbInterfaceTextElementRenderObj?[] _texts16C = new EnbInterfaceTextElementRenderObj?[Lines], _more194 = new EnbInterfaceTextElementRenderObj?[Lines];
    /// <summary>+0x98C: what cannot be chosen in this step. Retail has 500 of them, and at +0x1BC the names of as many lines, which are read from the lab here; nothing reads a mark behind the fifth.</summary>
    private readonly bool[] _absent98C = [true, true, true, true, true];
    /// <summary>+0xB80: what was chosen in each step; -1 nothing yet, -2 there is nothing.</summary>
    private readonly int[] _chosenB80 = [None, None, None];
    /// <summary>+0xB8C: the chosen line of the whole list; -1 none.</summary>
    public int ChosenB8C { get; private set; } = None;
    /// <summary>+0xB90: the first one that is shown; +0xB94: how many there are; and which of the two lists they are of.</summary>
    public int FirstB90 { get; private set; }
    public int CountB94 { get; private set; }
    private bool _namesAreRecent;
    /// <summary>+0xB98: the step the player is in; 3 the list; -1 none.</summary>
    public int StepB98 { get; private set; } = None;
    /// <summary>+0xB9C: 0 closed, 2 open.</summary>
    public int StateB9C { get; private set; }
    /// <summary>+0xBA0: the lab whose data it shows; retail keeps the address of the data, which can be gone.</summary>
    private EnbClientGameObject? _labBA0;
    /// <summary>+0xBA4: what it waits for.</summary>
    public int WaitsBA4 { get; private set; }
    /// <summary>+0xBA8: how long nothing moves.</summary>
    public float TimeBA8 { get; private set; }
    /// <summary>+0xBAC: it opened the hold, and closes it again.</summary>
    private bool _openedHoldBAC;
    /// <summary>+0xBAD: the list is that of the last ones.</summary>
    public bool RecentBAD { get; private set; }
    /// <summary>+0xBAE: the way for the components has opened.</summary>
    private bool _cameOutBAE;
    /// <summary>+0xBB0: the kind of item that was asked for.</summary>
    private int _itemBB0 = None;
    /// <summary>+0xBB4: the last press was the one that begins.</summary>
    private bool _beganBB4;
    /// <summary>+0xBB8: from when one more change is taken; +0xBC0: how many were made.</summary>
    private long _nextBB8;
    public uint RequestsBC0 { get; private set; }

    public EnbUiButtonGadget? GetButton(int place) => _buttonsD0[place];
    public EnbUiButtonGadget? GetLine(int place) => _linesE8[place];
    public EnbRenderObjClass? GetFrame(int step) => _frames110[step];
    public EnbManufacturingChoices? GetChoices(int step) => _choicesC0[step];
    public int GetChosen(int step) => _chosenB80[step];
    /// <summary>The check box of a tech level from 1 on; 10 is the one for all.</summary>
    public EnbCheckGadget? GetLevel(int level) => _levels11C[level - 1];
    public EnbCheckGadget? GetTwin(int level) => _twins120[level - 1];

    // ---- for Next's own window over this one, which has a list of its own as long as it is high ----

    /// <summary>Counts how often the list was read; what was begun last has succeeded, and nothing was begun since.</summary>
    internal int ListsRead { get; private set; }
    internal bool HasSucceeded { get; private set; }
    internal bool WaitsForResult => WaitsBA4 == ForResult;

    // What stands there as the quality that is expected and the range of it.
    private readonly byte[] _expected = new byte[0x40], _range = new byte[0x40];
    internal ReadOnlySpan<byte> Expected => ToEnd(_expected);
    internal ReadOnlySpan<byte> Range => ToEnd(_range);

    private static ReadOnlySpan<byte> ToEnd(ReadOnlySpan<byte> text) => text.IndexOf((byte)0) is var end and >= 0 ? text[..end] : text;

    /// <summary>The name of a line of the whole list, and of what can be chosen in a step.</summary>
    internal ReadOnlySpan<byte> GetName(int place) => Lab != null && StepB98 == Steps && (uint)place < (uint)CountB94 ? NameOf(Lab, _namesAreRecent, place) : default;

    internal ReadOnlySpan<byte> GetName(int step, int choice)
    {
        var lab = Lab;
        if (lab == null || choice < 0) return default;
        if (step == 0) return choice < CountOf(in lab->PrimaryCategories) ? EnbGadget.TextOf(((EnbPrimaryCategoryAuxData*)lab->PrimaryCategories.Begin[choice])->Name.Value) : default;
        if (step == 1)
        {
            var seconds = SecondsOf(lab, _chosenB80[0]);
            return seconds != null && choice < CountOf(in *seconds) ? EnbGadget.TextOf(((EnbCategoryAuxData*)seconds->Begin[choice])->Name.Value) : default;
        }
        var third = ThirdOf(lab, _chosenB80[0], _chosenB80[1], choice);
        return third != null ? EnbGadget.TextOf(third->Name.Value) : default;
    }

    /// <summary>As a press on that line of the whole list.</summary>
    internal void ChoosePlace(int place)
    {
        if (TimeBA8 != 0f) return;
        _beganBB4 = false;
        Click();
        ChooseAt(place);
    }

    /// <summary>As a press on a choice of the step the player is in, by its number.</summary>
    internal void Pick(int choice)
    {
        if (StepB98 is < 0 or >= Steps || _choicesC0[StepB98] is not { } choices) return;
        for (int i = 0; i < EnbManufacturingChoices.Count; i++)
            if (choices.GetChoice(i) == choice)
            {
                OnAction(FirstChoice + StepB98 * EnbManufacturingChoices.Count + i);
                return;
            }
    }

    /// <summary>As a press on the check box of a tech level, 10 for all.</summary>
    internal void PressLevel(int level)
    {
        if (_levels11C[level - 1] is not { } box || !box.IsEnabled()) return;
        box.SetOn(!box.On64);
        if (level > TechLevels) SetAllLevels(box.On64);
        else SetLevel(level, box.On64, true);
    }

    /// <summary>Not in the original client: with the first formulas that are asked for the server is told once to show all tech levels, whatever was chosen the last time. Set when they were asked for already (there was only one choice), it is told at once.</summary>
    internal bool AsksForAllLevels
    {
        get;
        set
        {
            field = value;
            if (value && StepB98 == Steps && !RecentBAD) TellAllLevels();
        }
    }

    private bool _asked;

    /// <summary>Next's own, with both interfaces: the same, once for each window (the station makes a new one each time), whoever asks.</summary>
    internal void AskForAllLevels()
    {
        if (_asked) return;
        _asked = true;
        AsksForAllLevels = true;
    }

    private void TellAllLevels()
    {
        if (!AsksForAllLevels) return;
        AsksForAllLevels = false;
        Client40!.GetSClient()!.SendTechLevelFilter(true, 0x1FF);
        foreach (var box in _levels11C) box?.SetOn(true);
    }

    internal EnbManufacturingLabAuxData* Lab => _labBA0 is { } lab ? (EnbManufacturingLabAuxData*)lab.AuxDataTree : null;

    /// <summary>005AFA00(view, layer) (RET 8; decompile).</summary>
    public EnbManufacturingWindow(EnbUiView view, in EnbRenderLayer layer) : base(new EnbBridgeInterfaceMesh("TSM01A", 1), view, in layer, 0xBC4)
    {
        _stationAC = view as IEnbStationTerminals;
        EnbInterfaceLayoutMap.Instance!.Load(EnbClientGameObject.Files!, LayoutFile);
    }

    /// <summary>vt+0 005AFCA0 -> 005AFCD0 (decompile): still open is asserted (00B79954, line 0x8A).</summary>
    protected override void Destruct()
    {
        if (StateB9C != 0) EnbRetailReport.ReportAssertionFailure(0x00B79954, File, 0x8A);
        for (int i = 0; i < Steps; i++)
        {
            _choicesC0[i]?.Destroy();
            _choicesC0[i] = null;
            _frames110[i]?.ReleaseRef();
            _frames110[i] = null;
        }
        SliderB0?.Detach();
        SliderB0 = null;
        Mesh84.DeleteItems(-1);
        ComponentsB4?.Release();
        TargetB8?.Release();
        OverrideBC?.Release();
        ComponentsB4 = TargetB8 = OverrideBC = null;
        EnbInterfaceLayoutMap.Instance?.Release(EnbClientGameObject.Files!, LayoutFile);
        DropTexts();
        base.Destruct();
    }

    private void DropTexts()
    {
        for (int i = 0; i < Lines; i++)
        {
            _texts16C[i]?.ReleaseRef();
            _more194[i]?.ReleaseRef();
            _texts16C[i] = _more194[i] = null;
        }
    }

    /// <summary>vt+0x54 005AFFC0 (raw at the check boxes, the bar and the choices, else decompile): the buttons (one that is not in the model is left out), the lines "desc00" and on, the check boxes "T_LEV_ON_01" and "T_LEV_OFF_01" and on, Escape for the first
    /// button, the bar, the slots "TSM01A.E00" to "E05", "TSM01A.RESULT" and "TSM01A.OVER" in the same view, the choices "item01", "cat01", "sub01" and on with their frames. Without its model nothing, where retail reads through a null.</summary>
    public override void Load()
    {
        if (Mesh84.Model1C is not { } model) return;
        for (int i = 0; i < _buttonsD0.Length; i++)
        {
            // 00B81850
            if (FindPart(model, i switch { Exit => "exit", 1 => "item00", 2 => "cat00", 3 => "sub00", Recent => "recent00", _ => "go" }) is not { } part) continue;
            Add(_buttonsD0[i] = new EnbUiButtonGadget(part, in Layer88, 0x55, 3), i + 1);
            part.ReleaseRef();
        }
        if (_buttonsD0[Recent] is { } recent && EnbW3DAssetManager.Instance!.GetTexture("IM_recent.tga", 0, 0, true) is { } picture)
        {
            recent.SetTexture(picture);
            recent.Flags2C &= ~0x40u;
            recent.SetLocalizedTooltip("UI_MANUFACTURE\0"u8, "ICON_RECENT\0"u8);
            picture.ReleaseRef();
        }
        _buttonsD0[Go]?.SetLocalizedTooltip("UI_MANUFACTURE\0"u8, "ICON_GO\0"u8);
        for (int i = 0; i < Lines; i++) Add(_linesE8[i] = new EnbUiButtonGadget(Mesh84, $"desc{i:00}", in Layer88, 0x55, 3), FirstLine + i);
        for (int i = 0; i <= TechLevels; i++)
        {
            _levels11C[i] = MakeLevel(model, FirstLevelOn + i, $"T_LEV_ON_{i + 1:00}", i + 1, false);
            _twins120[i] = MakeLevel(model, FirstLevelOff + i, $"T_LEV_OFF_{i + 1:00}", i + 1, true);
        }
        var escape = new EnbInputEvent { Key = 0x1B };
        Keys4C.Add(in escape, 1);
        SliderB0 = new EnbSliderGadget(false, in Layer88);
        SliderB0.Attach(model, false, 1);
        Gadgets64.Add(SliderB0, Bar, View48);
        ComponentsB4 = AddSlots(model, 6, "TSM01A.E%02d", EnbInventoryWindowKind.ManufactureDisplay);
        TargetB8 = AddSlots(model, 1, "TSM01A.RESULT", EnbInventoryWindowKind.ManufactureSlot);
        for (int i = 0; i < Steps; i++)
        {
            // 00B81840; the ids of 00B818A8
            string name = i switch { 0 => "item", 1 => "cat", _ => "sub" };
            var choices = _choicesC0[i] = new EnbManufacturingChoices(i);
            for (int j = 0; j < EnbManufacturingChoices.Count; j++)
            {
                EnbUiButtonGadget? button = null;
                if (FindPart(model, $"{name}{j + 1:00}") is { } part)
                {
                    button = new EnbUiButtonGadget(part, in Layer88, 0x55, 3);
                    button.SetSort(-1);
                    Gadgets64.Add(button, FirstChoice + i * EnbManufacturingChoices.Count + j, View48, borrowed: true);
                    AddMeshGadget(button);
                    part.ReleaseRef();
                }
                choices.SetPlace(j, button, FindPart(model, $"{name}{j + 1:00}f"));
            }
            choices.Hide(true);
            _frames110[i] = model.GetSubObjectByName(name + "00f");
            _frames110[i]?.SetHidden(true);
        }
        OverrideBC = AddSlots(model, 1, "TSM01A.OVER", EnbInventoryWindowKind.ManufacturingOverride);
        var tutorial = model.GetSubObjectByName("tutorial");
        tutorial?.SetHidden(true);
        tutorial?.ReleaseRef();
    }

    private static EnbRenderObjClass? FindPart(EnbRenderObjClass model, string name)
    {
        var part = model.GetSubObjectByName(name);
        if (part is not null) EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(part, false);
        return part;
    }

    private void Add(EnbUiButtonGadget gadget, int id)
    {
        Gadgets64.Add(gadget, id, View48);
        AddMeshGadget(gadget);
    }

    private EnbPartsInventoryWindow AddSlots(EnbRenderObjClass model, int count, string format, EnbInventoryWindowKind kind)
    {
        var slots = new EnbPartsInventoryWindow(Client40?.GetSClient(), model, count, format, kind);
        slots.Load();
        slots.SetView(View48, false);
        return slots;
    }

    /// <summary>005B6410(id, name, level, twin) (RET 0x10; raw), and what 005AFFC0 does with it: the box can be pressed and is shown, the twin neither; both are off. A part that is not there is reported ("!robj" 00B7200C, line 0x6BD).</summary>
    private EnbCheckGadget? MakeLevel(EnbRenderObjClass model, int id, string name, int level, bool twin)
    {
        if (FindPart(model, name) is not { } part)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B7200C, File, 0x6BD);
            return null;
        }
        var box = twin ? new EnbCheckGadget(part, in Layer88, 0) : new LevelBox(this, part, in Layer88, level);
        Gadgets64.Add(box, id, View48);
        box.SetSort(-1);
        part.ReleaseRef();
        box.SetEnabled(!twin);
        box.SetHidden(twin);
        box.SetOn(false);
        return box;
    }

    /// <summary>The check box of a tech level (0x70 bytes, vtable 00AF2DF8; +0x68 the window, +0x6C the level) and the one for all (0x6C bytes, vtable 00AF2EBC, the level 10).</summary>
    private sealed class LevelBox(EnbManufacturingWindow window, EnbRenderObjClass part, in EnbRenderLayer layer, int level) : EnbCheckGadget(part, in layer, 0x55)
    {
        /// <summary>vt+0x2C 005B6680, and 005B6720 for all of them (RET 0x10): changed, the window is told.</summary>
        public override bool OnEvent(ref EnbInputEvent e, float x, float y, uint events)
        {
            if (!base.OnEvent(ref e, x, y, events)) return false;
            if (level > TechLevels) window.SetAllLevels(On64);
            else window.SetLevel(level, On64, true);
            return true;
        }
    }

    /// <summary>vt+0x7C 005B0B40(view, open) (RET 8; decompile): with its slots; the layer of the model stays as it was made.</summary>
    public override void SetView(EnbUiView? view, bool open)
    {
        SetViewBase(view, open);
        ComponentsB4?.SetView(view, open);
        TargetB8?.SetView(view, open);
        OverrideBC?.SetView(view, open);
    }

    /// <summary>vt+0x58 OpenManufacturingTerminal 005B0BB0 (raw), on its own layer: the server is told, the hold beside it, nothing chosen, the camera goes there, what the lab says; where there is only one choice it is made.</summary>
    public override void Open()
    {
        if (Mesh84.Model1C is not { } model) return;
        var sclient = Client40!.GetSClient()!;
        sclient.SendManufacturingMode(1);
        if (StateB9C != 0) return;
        var sort = new EnbLocalInterfaceSort(this);
        try
        {
            StateB9C = 2;
            _openedHoldBAC = sclient.PlayerWindows1284?.Open(0) ?? false;
            StepB98 = None;
            ShowLevels();
            _chosenB80.AsSpan().Fill(None);
            ChosenB8C = None;
            SliderB0!.SetRange(0f, Lines, true);
            FindFirst();
            var texts = EnbAttachedTexts.Instance!;
            texts.Add(model);
            var title = texts.Get("Name_tsm01a\0"u8, model);
            if (model.GetSubObjectByName("name") is { } plate)
            {
                title.SetStaticSortLevel(plate.GetStaticSortLevel() - 1);
                plate.ReleaseRef();
            }
            DropTexts();
            for (int i = 0; i < Lines; i++)
            {
                var text = _texts16C[i] = Hold(texts, "desc%02d_tsm01a\0"u8, i, model);
                if (_linesE8[i]?.Object30 is { } part) text.SetStaticSortLevel(part.GetStaticSortLevel() + 1);
                text.SetTextWidgetText("\0"u8, 0);
                (_more194[i] = Hold(texts, "var%02d_tsm01a\0"u8, i, model)).SetTextWidgetText("\0"u8, 0);
            }
            _stationAC?.GoToTerminal(2, "FE_COMP1");
            ComponentsB4!.Open();
            TargetB8!.Open();
            OverrideBC!.Open();
            OpenMesh();
            if (sclient.GetManufacturingLab0074BF80() is { } lab) _labBA0 = lab;
            ShowData();
            ChooseTheOnlyOnes();
            ShowButtons();
            FindChoices(true);
            ShowLines();
            sclient.SendUiTrigger(0x17);
        }
        finally { sort.Close(); }
    }

    private static EnbInterfaceTextElementRenderObj Hold(EnbAttachedTexts texts, ReadOnlySpan<byte> format, int number, EnbRenderObjClass model)
    {
        Span<byte> name = stackalloc byte[0x20];
        name.Clear();
        var line = new EnbCrtSnprintf(name, format);
        line.Int(number);
        line.End();
        return texts.Hold(name, model);
    }

    /// <summary>vt+0x5C CloseManufacturingTerminal 005B10A0 (decompile). Unlike retail nothing is told for one that is closed already.</summary>
    public override void Close()
    {
        if (StateB9C == 0) return;
        StateB9C = 0;
        _stationAC?.LeaveTerminal(2);
        _cameOutBAE = false;
        var sclient = Client40!.GetSClient()!;
        sclient.SendManufactureAction(Nothing);
        sclient.SendManufacturingMode(0);
        ComponentsB4!.Close();
        TargetB8!.Close();
        OverrideBC!.Close();
        if (_openedHoldBAC) sclient.PlayerWindows1284?.Close(0, true);
        _labBA0 = null;
        EnbAttachedTexts.Instance!.Remove(Mesh84.Model1C);
        CloseMesh();
        sclient.SendUiTrigger(0x18);
        for (int i = 0; i < Lines; i++)
        {
            _texts16C[i]?.SetTextWidgetText("\0"u8, 0);
            _more194[i]?.SetTextWidgetText("\0"u8, 0);
        }
    }

    private int? GetValidity(uint least)
    {
        var lab = Lab;
        return lab != null && lab->Validity.Property.State >= least ? (int)lab->Validity.Value : null;
    }

    /// <summary>vt+0x60 UpdateManufacturingTerminal 005B1230 (raw at its start and its end, else decompile). The components of what was chosen are there: the way for them opens. The answer to what was begun is one of the four that end an attempt: it is a
    /// success, whichever it is, and the same thing is asked for again.</summary>
    public override void Step()
    {
        ShowNews();
        if (StepWaiting()) ShowButtons();
        FindFirst();
        base.Step();
        foreach (var choices in _choicesC0) choices?.Step();
        long now = Client40!.FrameTime10BC;
        if (now <= _nextBB8 || RequestsBC0 == 0) return;
        _nextBB8 = now + RequestPause;
        if (--RequestsBC0 < MostRequests) ShowLevels();
    }

    // True: the buttons are looked at.
    private bool StepWaiting()
    {
        if (TimeBA8 != 0f)
        {
            var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
            TimeBA8 -= EnbX87.MulU32(dx8.TextureClock - dx8.PreviousTextureClock, 0.001f);
            if (TimeBA8 >= 0f) return false;
            TimeBA8 = 0f;
            ShowText(ResultText, "\0"u8);
            return true;
        }
        var lab = Lab;
        if (lab == null) return false;
        // Raw 005B12B2 to 005B14AE: while nothing is waited for the buttons are looked at in every frame. Everything they go by is of the laboratory or changes where they are looked at anyway, but for what is
        // taken out, which darkens "go" for one frame; so here it is done when one of these is new.
        if (WaitsBA4 == ForNothing) return lab->Object.Property.State > 1 || _takenOut;
        if (WaitsBA4 == ForComponents)
        {
            if (lab->ManufactureComponents.Property.State <= 1) return false;
            WaitsBA4 = ForNothing;
            if (RecentBAD) ShowKind();
            if (!_cameOutBAE)
            {
                Mesh84.QueueOwnAnimation(0, "tsm01a.tsm01a-1", 0, 0, 0, 0, -1);
                _cameOutBAE = true;
            }
            OverrideBC?.SetDrags(true);
            return true;
        }
        // 00846210: 0xE to 0x11.
        if (WaitsBA4 != ForResult || GetValidity(1) is not (>= 0xE and <= 0x11)) return false;
        WaitsBA4 = ForNothing;
        ShowText(ResultText, "Attempt Succeeded\0"u8);
        HasSucceeded = true;
        EnbBridgeInterfaceMesh.PlaySound("success_1.wav"u8);
        if (RecentBAD) ShowRecent();
        AskFor(_itemBB0);
        ShowLines();
        return true;
    }

    // In line in 005B1230 and 005B16C0: the last ones, none chosen, all out of the lab. The list is filled twice, as in retail (005B3580 does it again).
    private void ShowRecent()
    {
        ReadRecent(1);
        ShowLevels();
        ChosenB8C = None;
        ReadRecent(1);
        ShowButtons();
        TakeAllOut();
    }

    /// <summary>vt+0x68 005B16C0(id) (RET 4; decompile, the lines raw): 1 (and Escape) the player wants to go, 2 to 4 back to a step, 5 the last ones, 6 make it, 8 to 17 a line, 18 to 32 a choice, whose step is the one he is in; each with its sound.</summary>
    public override bool OnAction(int id)
    {
        if (TimeBA8 != 0f) return true;
        _beganBB4 = false;
        switch (id)
        {
            case Exit + 1:
                EnbBridgeInterfaceMesh.PlaySound("Roll_Select02b.wav"u8);
                _stationAC?.AskToLeave();
                return true;
            case >= Step0 + 1 and <= Step0 + Steps:
                Click();
                GoToStep(id - (Step0 + 1));
                return true;
            case Recent + 1:
                Click();
                if (RecentBAD) return true;
                _itemBB0 = None;
                RecentBAD = true;
                _chosenB80.AsSpan().Fill(None);
                ShowRecent();
                return true;
            case Go + 1:
                EnbBridgeInterfaceMesh.PlaySound("manufacture_1.wav"u8);
                _beganBB4 = true;
                Begin();
                return true;
            case >= FirstLine and < FirstLine + Lines:
                Click();
                ChooseLine(id - FirstLine);
                return true;
            case >= FirstChoice and < FirstChoice + Steps * EnbManufacturingChoices.Count:
                Click();
                Choose((id - FirstChoice) % EnbManufacturingChoices.Count);
                return true;
            default:
                return false;
        }
    }

    private static void Click() => EnbBridgeInterfaceMesh.PlaySound("fontclick.wav"u8);

    // In line in 005B16C0. Retail looks only whether the list has as many as the line's own number, and reads behind a list that ends above it.
    private void ChooseLine(int line) => ChooseAt(FirstB90 + line);

    private void ChooseAt(int place)
    {
        if (place >= CountB94 || StepB98 != Steps) return;
        ChosenB8C = place;
        var lab = Lab;
        if (lab != null)
        {
            ref var list = ref RecentBAD ? ref lab->PreviousAttempts : ref lab->KnownFormula;
            if (list.Property.State != 0 && ChosenB8C < list.End - list.Begin) AskFor(((EnbFormulaAuxData*)list.Begin[ChosenB8C])->ItemID.Value);
        }
        ShowLines();
        ShowButtons();
    }

    /// <summary>005B1AF0(which, on, text) (RET 0xC; decompile), here for texts that are shown.</summary>
    private void ShowText(int which, ReadOnlySpan<byte> text)
    {
        if (which is RangeText or ExpectedText)
        {
            var kept = which == RangeText ? _range : _expected;
            var said = ToEnd(text);
            kept.AsSpan().Clear();
            said[..Math.Min(said.Length, kept.Length - 1)].CopyTo(kept);
        }
        var element = GetText(which);
        element.SetTextWidgetText(text, 0);
        element.SetHidden(false);
    }

    private EnbInterfaceTextElementRenderObj GetText(int which) => EnbAttachedTexts.Instance!.Get(which switch
    {
        GoText => "Go_tsm01a\0"u8, CostText => "Cost_tsm01a\0"u8, RangeText => "Quality_Range_tsm01a\0"u8, ExpectedText => "Expected_Quality_tsm01a\0"u8, _ => "Result_tsm01a\0"u8,
    }, Mesh84.Model1C);

    // In line at each place where the list is emptied.
    private void Clear()
    {
        _absent98C.AsSpan().Fill(true);
        CountB94 = 0;
        SliderB0!.SetRange(0f, Lines, true);
        FindFirst();
    }

    /// <summary>005B1C20(step) (RET 4; decompile): back to a step, or, when the player is in it already, to the list he had.</summary>
    private void GoToStep(int step)
    {
        RecentBAD = false;
        Clear();
        var lab = Lab;
        if (lab == null) return;
        if (StepB98 != step)
        {
            StepB98 = step;
            ShowLevels();
            FindChoices(true);
            ShowLines();
        }
        else
        {
            StepB98 = Steps;
            ShowLevels();
            _choicesC0[step]?.Hide(false);
            foreach (var text in _texts16C) if (text is not null) text.Byte4E4 = 1;
            if (lab->KnownFormula.Property.State == 0) EnbRetailReport.ReportAssertionFailure(0x00B81AE8, File, 0x2AD);
            ReadList(false, lab->KnownFormula.Property.State != 0);
        }
        ShowButtons();
        TakeAllOut();
    }

    /// <summary>005B2060(place) (RET 4; raw): a choice in the step the player is in; the steps behind it are open again. After the third the formulas are asked for.</summary>
    private void Choose(int place)
    {
        // A step of -1, without a lab, reads before the table in retail.
        if (StepB98 is >= 0 and < Steps && _choicesC0[StepB98] is { } choices && choices.GetButton(place) is { } button && button.IsEnabled())
        {
            _chosenB80[StepB98] = choices.GetChoice(place);
            _chosenB80.AsSpan(StepB98 + 1).Fill(None);
            ChosenB8C = None;
            StepB98++;
            ShowLevels();
            if (StepB98 == Steps) AskForFormulas();
        }
        FindChoices(true);
        ShowLines();
        ShowButtons();
    }

    // __ftol of the bar's value; 005B2950, and in line in 005B1230 and 005B3260.
    private void FindFirst()
    {
        int first = (int)EnbX87.Ftol(SliderB0!.Value_D4);
        if (FirstB90 == first) return;
        FirstB90 = first;
        ShowLines();
    }

    /// <summary>005B2230 (decompile): the names of the lines, the chosen one in the other colour, or the choices of the step. Without a lab they stay.</summary>
    private void ShowLines()
    {
        var lab = Lab;
        if (lab == null) return;
        if (StepB98 != Steps)
        {
            foreach (var text in _texts16C)
            {
                if (text is null) continue;
                text.Byte4E4 = 0;
                text.SetTextWidgetText("\0"u8, 0);
            }
            for (int i = 0; i < Steps; i++)
            {
                if (i == StepB98) _choicesC0[i]?.Show(_absent98C, _chosenB80[0], _chosenB80[1]);
                else _choicesC0[i]?.Hide(false);
            }
            return;
        }
        Span<byte> name = stackalloc byte[0x40];
        for (int i = 0; i < Lines; i++)
        {
            if (_texts16C[i] is not { } text || _more194[i] is not { } more) continue;
            name.Clear();
            if (FirstB90 + i < CountB94)
            {
                // Retail copies the whole name into its 0x40 bytes.
                var full = NameOf(lab, _namesAreRecent, FirstB90 + i);
                full[..Math.Min(full.Length, name.Length - 1)].CopyTo(name);
            }
            text.SetTextWidgetText(name, 0);
            text.Byte4E4 = 1;
            more.SetTextWidgetText("\0"u8, 0);
            bool chosen = ChosenB8C == FirstB90 + i;
            text.SetActiveColour(chosen);
            more.SetActiveColour(chosen);
        }
        foreach (var choices in _choicesC0) choices?.Hide(false);
    }

    private static ReadOnlySpan<byte> NameOf(EnbManufacturingLabAuxData* lab, bool recent, int place)
    {
        ref var list = ref recent ? ref lab->PreviousAttempts : ref lab->KnownFormula;
        return place < list.End - list.Begin ? EnbGadget.TextOf(((EnbFormulaAuxData*)list.Begin[place])->ItemName.Value) : default;
    }

    private void LightGo(bool on)
    {
        _buttonsD0[Go]?.SetEnabled(on);
        var text = GetText(GoText);
        text.Field2FC = on ? 1f : Dim;
        text.Byte4C5 = 0;
    }

    /// <summary>005B2480 (decompile): what was chosen in each step, the one he is in flashes; it can begin when the lab says so and nothing is waited for, else no quality is shown.</summary>
    private void ShowButtons()
    {
        _takenOut = false;
        for (int i = 0; i < Steps; i++)
        {
            ShowPicture(i);
            if (_buttonsD0[Step0 + i] is not { } button) continue;
            if (StepB98 == i)
            {
                button.StartFlash(false, null);
                button.Flags2C |= 0x800;
            }
            else
            {
                button.StopFlash();
                button.Flags2C &= ~0x800u;
            }
        }
        bool can = WaitsBA4 == ForNothing && GetValidity(1) == CanBegin;
        LightGo(can);
        if (!can) HideQuality();
        _buttonsD0[Exit]?.SetEnabled(true);
    }

    private void HideQuality()
    {
        ShowText(RangeText, "\0"u8);
        ShowText(ExpectedText, "\0"u8);
    }

    private static int CountOf(in EnbAuxDataObject list) => (int)(list.End - list.Begin);

    private static EnbAuxDataObject* SecondsOf(EnbManufacturingLabAuxData* lab, int first)
        => (uint)first < (uint)CountOf(in lab->PrimaryCategories) ? &((EnbPrimaryCategoryAuxData*)lab->PrimaryCategories.Begin[first])->Categories : null;

    private static EnbAuxDataObject* ThirdsOf(EnbManufacturingLabAuxData* lab, int first, int second)
    {
        var seconds = SecondsOf(lab, first);
        return seconds != null && (uint)second < (uint)CountOf(in *seconds) ? &((EnbCategoryAuxData*)seconds->Begin[second])->Subcategories : null;
    }

    private static EnbSubcategoryAuxData* ThirdOf(EnbManufacturingLabAuxData* lab, int first, int second, int third)
    {
        var thirds = ThirdsOf(lab, first, second);
        return thirds != null && (uint)third < (uint)CountOf(in *thirds) ? (EnbSubcategoryAuxData*)thirds->Begin[third] : null;
    }

    /// <summary>005B3D70 (decompile): the subcategory is one the player has formulas of.</summary>
    private static bool IsVisible(EnbManufacturingLabAuxData* lab, int first, int second, int third)
    {
        var it = ThirdOf(lab, first, second, third);
        return it != null && it->Visible.Value != 0;
    }

    /// <summary>005B3CA0 (decompile): the category has such a subcategory.</summary>
    private static bool IsVisible(EnbManufacturingLabAuxData* lab, int first, int second)
    {
        var thirds = ThirdsOf(lab, first, second);
        for (int i = 0; thirds != null && i < CountOf(in *thirds); i++) if (IsVisible(lab, first, second, i)) return true;
        return false;
    }

    private static bool IsVisible(EnbManufacturingLabAuxData* lab, int first)
    {
        var seconds = SecondsOf(lab, first);
        for (int i = 0; seconds != null && i < CountOf(in *seconds); i++) if (IsVisible(lab, first, i)) return true;
        return false;
    }

    private int CountChoices(EnbManufacturingLabAuxData* lab, int step)
    {
        if (step == 0) return CountOf(in lab->PrimaryCategories);
        var list = step == 1 ? SecondsOf(lab, _chosenB80[0]) : ThirdsOf(lab, _chosenB80[0], _chosenB80[1]);
        return list != null ? CountOf(in *list) : 0;
    }

    private bool IsVisibleIn(EnbManufacturingLabAuxData* lab, int step, int place) => step switch
    {
        0 => IsVisible(lab, place), 1 => IsVisible(lab, _chosenB80[0], place), _ => IsVisible(lab, _chosenB80[0], _chosenB80[1], place),
    };

    /// <summary>RefreshManufacturingCategoryBrowser 005B2BD0(also when nothing is new) (RET 4; decompile): what can be chosen in this step.</summary>
    private void FindChoices(bool always)
    {
        if (RecentBAD || StepB98 == Steps) return;
        var lab = Lab;
        if (lab == null || lab->PrimaryCategories.Property.State < (always ? 1u : 2u)) return;
        Clear();
        if (StepB98 >= 0)
        {
            int count = Math.Min(CountChoices(lab, StepB98), _absent98C.Length);
            for (int i = 0; i < count; i++) _absent98C[i] = !IsVisibleIn(lab, StepB98, i);
        }
        ShowLines();
    }

    /// <summary>SendSelectedManufacturingSubcategoryRequest 005B2FE0 (decompile): the server is asked for the formulas of the subcategory.</summary>
    private void AskForFormulas()
    {
        var lab = Lab;
        if (StepB98 != Steps || lab == null || lab->PrimaryCategories.Property.State == 0) return;
        var third = ThirdOf(lab, _chosenB80[0], _chosenB80[1], _chosenB80[2]);
        if (third == null) return;
        Client40!.GetSClient()!.SendManufacturingCategory((int)third->ID.Value);
        TellAllLevels();
        Clear();
        RecentBAD = false;
        ShowLevels();
    }

    /// <summary>PopulateManufacturingFormulaList 005B3260(formulas) (RET 4; decompile): up to the first one without a name; the one that was asked for is the chosen one, and the list goes as far as it must for that to be seen.</summary>
    private void ReadList(bool recent, bool there)
    {
        var lab = Lab;
        ListsRead++;
        CountB94 = 0;
        int chosen = None;
        _namesAreRecent = recent;
        if (there)
        {
            ref var list = ref recent ? ref lab->PreviousAttempts : ref lab->KnownFormula;
            for (int i = 0; i < CountOf(in list) && !NameOf(lab, recent, i).IsEmpty; i++)
            {
                CountB94++;
                if (_itemBB0 != None && _itemBB0 == ((EnbFormulaAuxData*)list.Begin[i])->ItemID.Value) chosen = i;
            }
        }
        ChosenB8C = chosen;
        SliderB0!.SetRange(CountB94, Lines, true);
        FindFirst();
        int first = (int)EnbX87.Ftol(SliderB0.Value_D4);
        if (chosen >= 0)
        {
            if (chosen < first) SliderB0.SetValue(chosen, false);
            else if (chosen > first + Lines - 1) SliderB0.SetValue(chosen - (Lines - 1), false);
            FindFirst();
        }
        StepB98 = Steps;
        ShowLines();
        ShowLevels();
    }

    /// <summary>005B3580 (RET 4), and in line in 005B1230, 005B16C0 and 005B5320: the last ones, when they are at least that new.</summary>
    private void ReadRecent(uint least)
    {
        var lab = Lab;
        if (lab != null && lab->PreviousAttempts.Property.State >= least) ReadList(true, true);
    }

    /// <summary>SendManufactureSetItemId 005B39B0(kind of item) (RET 4; raw): the server is asked for the components of that; not for -1.</summary>
    private void AskFor(int item)
    {
        if (item == None) return;
        Client40!.GetSClient()!.SendManufactureItem(item);
        WaitsBA4 = ForComponents;
        _itemBB0 = item;
    }

    /// <summary>ExecuteSelectedManufacturingFormula 005B3A70 (decompile): nothing without a chosen one; what is changed stays where it is until the next components come.</summary>
    private void Begin()
    {
        if (ChosenB8C < 0) return;
        Client40!.GetSClient()!.SendManufactureAction(Make);
        HasSucceeded = false;
        WaitsBA4 = ForResult;
        TimeBA8 = Pause;
        OverrideBC?.SetDrags(false);
        LightGo(false);
    }

    /// <summary>005B3E00 (decompile): where only one kind can be chosen it is; then its category and its subcategory in the same way. None at all: -2.</summary>
    private void ChooseTheOnlyOnes()
    {
        var lab = Lab;
        if (lab == null || lab->PrimaryCategories.Property.State == 0) return;
        for (int step = 0; step < Steps; step++)
        {
            int count = 0, last = None;
            for (int i = 0; i < CountChoices(lab, step); i++)
            {
                if (!IsVisibleIn(lab, step, i)) continue;
                count++;
                last = i;
            }
            if (step == 0 && count == 0) _chosenB80[0] = NothingThere;
            if (count != 1) return;
            if (step == 0) StepB98 = 0;
            FindChoices(true);
            _chosenB80[step] = last;
            ShowPicture(step);
            StepB98 = step + 1;
            ShowLevels();
        }
        AskForFormulas();
    }

    /// <summary>005B42F0(step) (RET 4; raw at its start): what was chosen in a step. One that is open, behind those that are chosen, has "IM_default.tga"; for one that cannot be chosen yet there is no picture.</summary>
    private void ShowPicture(int step)
    {
        if (_buttonsD0[Step0 + step] is not { } button) return;
        int a = _chosenB80[0], b = _chosenB80[1], c = _chosenB80[2];
        bool open = step switch { 0 => a < 0 && a != NothingThere, 1 => a >= 0 && b < 0, _ => a >= 0 && b >= 0 && c < 0 };
        var texture = EnbManufacturingChoices.FindPicture(button, open ? -1 : step, a, b, c);
        if (texture is not null) button.SetTexture(texture);
        button.SetEnabled(texture is not null);
        button.SetHidden(texture is null);
        _frames110[step]?.SetHidden(texture is null);
        texture?.ReleaseRef();
    }

    /// <summary>005B4680 (decompile): where the lab has the kind of the thing: that is what was chosen.</summary>
    private void ShowKind()
    {
        var lab = Lab;
        if (lab == null || lab->CurrentItemCategory.Property.State == 0 || lab->PrimaryCategories.Property.State == 0) return;
        for (int a = 0; a < CountOf(in lab->PrimaryCategories); a++)
        {
            for (int b = 0; b < CountOf(in *SecondsOf(lab, a)); b++)
            {
                for (int c = 0; c < CountOf(in *ThirdsOf(lab, a, b)); c++)
                {
                    if (ThirdOf(lab, a, b, c)->ID.Value != lab->CurrentItemCategory.Value) continue;
                    (_chosenB80[0], _chosenB80[1], _chosenB80[2]) = (a, b, c);
                    for (int i = 0; i < Steps; i++) ShowPicture(i);
                    return;
                }
            }
        }
    }

    // The buttons are looked at in the next frame.
    private bool _takenOut;

    /// <summary>005B4850 (decompile): all out of the lab.</summary>
    private void TakeAllOut()
    {
        _takenOut = true;
        Client40!.GetSClient()!.SendManufactureAction(Nothing);
        LightGo(false);
        HideQuality();
    }

    private void ShowCost(ulong cost)
    {
        Span<byte> text = stackalloc byte[EnbNumberText.Size];
        EnbNumberText.Write((long)cost, false, text);
        ShowText(CostText, text);
    }

    // Raw 005B4D65..005B4E99 and 005B56F0..005B5824: a quality lies between 0 and 3, which is reported when it does not, by retail with the lines of each place.
    private static void WriteRange(Span<byte> text, float least, float most, int line, bool percent)
    {
        text.Clear();
        if (least == -1f || most == -1f)
        {
            "N/A"u8.CopyTo(text);
            return;
        }
        if (least < 0f)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B81BBC, File, line);
            least = 0f;
        }
        if (most > 3f)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B81BA4, File, line + 1);
            most = 3f;
        }
        if (least > most)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B81B84, File, line + 2);
            least = most;
        }
        if (least == most) WritePercent(text, least, percent);
        else
        {
            var both = new EnbCrtSnprintf(text, percent ? "%2.0f%% to %2.0f%%\0"u8 : "%2.0f%%-%2.0f%%\0"u8);
            both.Float(least * 100f);
            both.Float(most * 100f);
            both.End();
        }
    }

    private static void WritePercent(Span<byte> text, float value, bool percent)
    {
        var line = new EnbCrtSnprintf(text, percent ? "%2.0f%%\0"u8 : "%2.0f\0"u8);
        line.Float(value * 100f);
        line.End();
    }

    // Raw 005B4F6C..005B500F.
    private static void WriteExpected(Span<byte> text, float value, int line, bool percent)
    {
        text.Clear();
        if (value == -1f)
        {
            "N/A"u8.CopyTo(text);
            return;
        }
        if (value < 0f)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B81B4C, File, line);
            value = 0f;
        }
        else if (value > 3f)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B81B30, File, line + 1);
            value = 3f;
        }
        WritePercent(text, value, percent);
    }

    private void ReadLevels(EnbManufacturingLabAuxData* lab)
    {
        for (int i = 1; i <= TechLevels; i++) SetLevel(i, (lab->TechLevelFilterBitfield.Value & 1u << i - 1) != 0, false);
    }

    /// <summary>005B4B10 (decompile, the qualities raw): what the lab says when the window opens. A single quality has no "%" here, which it has when it comes later (retail).</summary>
    private void ShowData()
    {
        var lab = Lab;
        ShowCost(lab != null && lab->NegotiatedCost.Property.State != 0 ? lab->NegotiatedCost.Value : 0);
        Span<byte> text = stackalloc byte[0x40];
        bool there = lab != null && lab->MinimumQuality.Property.State != 0 && lab->MaximumQuality.Property.State != 0;
        WriteRange(text, there ? lab->MinimumQuality.Value : -1f, there ? lab->MaximumQuality.Value : -1f, 0x5C1, false);
        ShowText(RangeText, text);
        WriteExpected(text, lab != null && lab->ExpectedQuality.Property.State != 0 ? lab->ExpectedQuality.Value : -1f, 0x5D6, false);
        ShowText(ExpectedText, text);
        if (lab != null && lab->TechLevelFilterBitfield.Property.State != 0) ReadLevels(lab);
    }

    /// <summary>005B5320 (decompile, the qualities raw): what is new: why it cannot be done (in the chat, but not after the player has begun), the price, the qualities, the tech levels, and the list or the choices.</summary>
    private void ShowNews()
    {
        var lab = Lab;
        if (lab == null) return;
        if (!_beganBB4 && GetValidity(2) is { } validity && ReasonOf(validity) is { IsEmpty: false } why) SayWhy(why);
        if (lab->NegotiatedCost.Property.State > 1) ShowCost(lab->NegotiatedCost.Value);
        Span<byte> text = stackalloc byte[0x40];
        if (lab->MinimumQuality.Property.State > 1 && lab->MaximumQuality.Property.State > 1)
        {
            WriteRange(text, lab->MinimumQuality.Value, lab->MaximumQuality.Value, 0x659, true);
            ShowText(RangeText, text);
        }
        if (lab->ExpectedQuality.Property.State > 1)
        {
            WriteExpected(text, lab->ExpectedQuality.Value, 0x66D, true);
            ShowText(ExpectedText, text);
        }
        if (lab->TechLevelFilterBitfield.Property.State > 1) ReadLevels(lab);
        if (RecentBAD) ReadRecent(2);
        else if (StepB98 != Steps) FindChoices(false);
        else if (lab->KnownFormula.Property.State > 1) ReadList(false, true); // 005B2F20
    }

    // "Unable to create X. Too difficult." : some of the reasons have a full stop of their own.
    private void SayWhy(ReadOnlySpan<byte> why)
    {
        EnbHeapString line = default;
        line.Construct();
        Append(ref line, "Unable to create "u8);
        Append(ref line, GetTargetName());
        Append(ref line, ". "u8);
        Append(ref line, why);
        Append(ref line, "."u8);
        Client40!.GetSClient()!.AddChatMessage(0x11, line.CStr(), false);
        line.Destruct();
    }

    private static void Append(ref EnbHeapString to, ReadOnlySpan<byte> text)
    {
        fixed (byte* p = text) to.Append(p, (uint)text.Length);
    }

    /// <summary>GetManufacturingTargetItemName 005B5CD0(data, client) (cdecl; decompile): what is to come out; "Unknown Item" and a report without a list (line 0x5F1), without an item in it (0x5F6), or for one the client has not heard of (0x5F9).
    /// </summary>
    private ReadOnlySpan<byte> GetTargetName()
    {
        var lab = Lab;
        if (lab == null || lab->ManufactureTarget.Property.State == 0) return Unknown(0x00B81C80, 0x5F1);
        int id = ((EnbItemAuxData*)lab->ManufactureTarget.Begin[0])->ItemTemplateID.Value;
        if (id == -1) return Unknown(0x00B81C64, 0x5F6);
        return Client40!.FindItem((uint)id) is { } item ? item.Name14.Span : Unknown(0x00B81C50, 0x5F9);
    }

    private static ReadOnlySpan<byte> Unknown(uint text, int line)
    {
        EnbRetailReport.ReportFailIfTriggered(text, File, line);
        return "Unknown Item"u8;
    }

    /// <summary>005B6060(text, "Validity") (cdecl; decompile): why it cannot be done; nothing for what is none or an end.</summary>
    private static ReadOnlySpan<byte> ReasonOf(int validity) => validity switch
    {
        0 or (>= 0xD and <= 0x11) => default,
        4 => "Missing sufficient credits"u8,
        5 => "Missing required component(s)"u8,
        6 => "Missing sufficient cargo room"u8,
        7 => "Missing required skill level"u8,
        8 => "Too difficult"u8,
        0xC => "Unique item already owned"u8,
        _ => "Unexpected error."u8,
    };

    /// <summary>005B6CA0 (raw), and in line at every place where one of the three changes: the check boxes are there with the list of what the player knows, as long as he has not changed them too often.</summary>
    private void ShowLevels()
    {
        bool on = !RecentBAD && StepB98 == Steps && RequestsBC0 <= MostRequests;
        foreach (var box in _levels11C)
        {
            box?.SetEnabled(on);
            box?.SetHidden(!on);
        }
    }

    private void CountRequest()
    {
        if (++RequestsBC0 <= MostRequests) return;
        fixed (byte* text = "Warning: Exceeded filter request count.  Please wait.\0"u8) Client40!.GetSClient()!.AddChatMessage(0x11, text, false);
        ShowLevels();
    }

    /// <summary>SetManufacturingTechLevelFilter 005B67C0(level, on, source) (RET 0xC; decompile): by the player, who has changed the box already (asserted, line 0x6DB): the server is told. The box for all is on when all nine are.</summary>
    private void SetLevel(int level, bool on, bool byPlayer)
    {
        if (_levels11C[level - 1] is { } box && box.On64 != on)
        {
            if (byPlayer) EnbRetailReport.ReportAssertionFailure(0x00B81E08, File, 0x6DB);
            box.SetOn(on);
        }
        if (byPlayer)
        {
            Client40!.GetSClient()!.SendTechLevelFilter(on, 1u << level - 1);
            CountRequest();
        }
        bool all = on;
        for (int i = 0; all && i < TechLevels; i++) all = _levels11C[i] is { On64: true };
        _levels11C[TechLevels]?.SetOn(all);
    }

    /// <summary>SetAllManufacturingTechLevelFilters 005B6A80(on, source) (RET 8; decompile), which only the player does.</summary>
    private void SetAllLevels(bool on)
    {
        Client40!.GetSClient()!.SendTechLevelFilter(on, 0x1FF);
        CountRequest();
        for (int i = 0; i < TechLevels; i++) _levels11C[i]?.SetOn(on);
    }
}
