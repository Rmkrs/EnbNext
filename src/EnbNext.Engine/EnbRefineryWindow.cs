using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The terminal of the refinery (0xB08 bytes, vtable 00AF6DBC, model TSM03A; ui_refinery.cpp, 005EB810..005EED10; "raw" stands where it was read): the list of what the player can make of resources, ten lines with a scroll
/// bar, the six components of the chosen one, once or as often as there is enough for. The data are those of the manufacturing lab, and the server does it. (From 005EED20 on ui_registration.cpp begins.) Type: base +0xAC,
/// +0xB08.</summary>
public sealed unsafe class EnbRefineryWindow : EnbMeshWindow
{
    /// <summary>00B85D00: ui_refinery.cpp.</summary>
    private const uint File = 0x00B85D00;

    private const int Exit = 0, Go = 1, Stack = 2;
    /// <summary>The lines, and the ids of the first line and of the bar.</summary>
    public const int Lines = 10;
    private const int FirstLine = 5, Bar = 0xF;
    /// <summary>The texts of the window, 00B85C48.</summary>
    private const int CreditsText = 0, GoText = 1, StackText = 2, CostText = 3, ResultText = 4;
    /// <summary>What the packet of the lab says: 0 all away, 2 once, 3 as often as it goes.</summary>
    private const int Nothing = 0, Once = 2, AllOfIt = 3;
    /// <summary><see cref="WaitsAF0"/>.</summary>
    private const int ForNothing = 0, ForComponents = 1, ForChoice = 2, ForResult = 3;
    /// <summary>"Validity" of the lab: it can begin.</summary>
    private const int CanBegin = 0xD;
    /// <summary>+0x2FC of a text that cannot be pressed.</summary>
    private const float Dim = 0.33f;

    private static ReadOnlySpan<byte> LayoutFile => "FA_TSM03A.INI\0"u8;
    private static readonly byte* s_money = EnbInternedText.Intern("Money"u8);

    /// <summary>+0xAC: the view it is in, as the station.</summary>
    private readonly IEnbStationTerminals? _stationAC;
    /// <summary>+0xB0: the scroll bar.</summary>
    public EnbSliderGadget? SliderB0 { get; private set; }
    /// <summary>+0xB4: the components; +0xB8: what comes out. Counted.</summary>
    public EnbPartsInventoryWindow? ComponentsB4 { get; private set; }
    public EnbPartsInventoryWindow? TargetB8 { get; private set; }
    /// <summary>+0xC0: close, once, all; +0xCC: the lines.</summary>
    private readonly EnbUiButtonGadget?[] _buttonsC0 = new EnbUiButtonGadget?[3], _linesCC = new EnbUiButtonGadget?[Lines];
    /// <summary>+0xF4: the texts of the lines, counted.</summary>
    private readonly EnbInterfaceTextElementRenderObj?[] _textsF4 = new EnbInterfaceTextElementRenderObj?[Lines];
    /// <summary>+0xAE0: the first one that is shown; +0xAE4: how many there are. (+0x11C, the names, and +0x8EC, a mark for each of 500: the names are read from the lab here, and nothing reads the marks.)</summary>
    public int FirstAE0 { get; private set; }
    public int CountAE4 { get; private set; }
    /// <summary>+0xAE8: 0 closed, 2 open.</summary>
    public int StateAE8 { get; private set; }
    /// <summary>+0xAEC: the lab whose data it shows; retail keeps the address of the data, which can be gone.</summary>
    private EnbClientGameObject? _labAEC;
    /// <summary>+0xAF0: what it waits for.</summary>
    public int WaitsAF0 { get; private set; }
    /// <summary>+0xAF4: a time after which the result goes; nothing in client.exe sets it.</summary>
    private float _timeAF4;
    /// <summary>+0xAF8: the chosen one; -1 none.</summary>
    public int ChosenAF8 { get; private set; }
    /// <summary>+0xAFC: it opened the hold, and closes it again.</summary>
    private bool _openedHoldAFC;
    /// <summary>+0xAFD: the way for the components has opened, which it does once.</summary>
    private bool _cameOutAFD;
    /// <summary>+0xB00: the kind of item that was asked for.</summary>
    private int _itemB00 = -1;
    /// <summary>+0xB05: the last press was one of the two that begin.</summary>
    private bool _beganB05;

    /// <summary>A button by its place; a line by its own.</summary>
    public EnbUiButtonGadget? GetButton(int place) => _buttonsC0[place];
    public EnbUiButtonGadget? GetLine(int place) => _linesCC[place];

    // ---- for Next's own window over this one, which has a list of its own as long as it is high ----

    /// <summary>Counts how often the list was read; what was begun last has succeeded, and nothing was begun since.</summary>
    internal int ListsRead { get; private set; }
    internal bool HasSucceeded { get; private set; }
    internal bool WaitsForResult => WaitsAF0 == ForResult;

    /// <summary>The line that is lit: after a try that failed none is chosen any more, which the lines say when they are written the next time, as when the list is moved (<see cref="WriteLines"/>).</summary>
    internal int LitPlace { get; private set; } = -1;
    internal void WriteLines() => ShowLines();

    /// <summary>The name of a line of the whole list.</summary>
    internal ReadOnlySpan<byte> GetName(int place) => Lab != null && (uint)place < (uint)CountAE4 ? NameOf(Lab, place) : default;

    /// <summary>As a press on that line of the whole list.</summary>
    internal void ChoosePlace(int place)
    {
        if (_timeAF4 != 0f) return;
        _beganB05 = false;
        EnbBridgeInterfaceMesh.PlaySound("fontclick.wav"u8);
        ChooseAt(place);
    }

    internal EnbManufacturingLabAuxData* Lab => _labAEC is { } lab ? (EnbManufacturingLabAuxData*)lab.AuxDataTree : null;

    /// <summary>005EB810(view, layer) (RET 8; decompile).</summary>
    public EnbRefineryWindow(EnbUiView view, in EnbRenderLayer layer) : base(new EnbBridgeInterfaceMesh("TSM03A", 1), view, in layer, 0xB08)
    {
        _stationAC = view as IEnbStationTerminals;
        ChosenAF8 = -1;
        EnbInterfaceLayoutMap.Instance!.Load(EnbClientGameObject.Files!, LayoutFile);
    }

    /// <summary>vt+0 005EBA20 -> 005EBA50 (decompile): still open is asserted (00B79954, line 0x5E).</summary>
    protected override void Destruct()
    {
        if (StateAE8 != 0) EnbRetailReport.ReportAssertionFailure(0x00B79954, File, 0x5E);
        SliderB0?.Detach();
        SliderB0 = null;
        ComponentsB4?.Release();
        TargetB8?.Release();
        ComponentsB4 = TargetB8 = null;
        EnbInterfaceLayoutMap.Instance?.Release(EnbClientGameObject.Files!, LayoutFile);
        DropTexts();
        base.Destruct();
    }

    private void DropTexts()
    {
        for (int i = 0; i < Lines; i++)
        {
            _textsF4[i]?.ReleaseRef();
            _textsF4[i] = null;
        }
    }

    /// <summary>vt+0x54 005EBC30 (decompile, the bar raw): the buttons (one that is not in the model is left out), the lines "desc00" and on, Escape for the first button, the bar on "slider_01", the slots "TSM03A.E00" to "E05" and
    /// "TSM03A.RESULT" in the same view. Without its model nothing, where retail reads through a null.</summary>
    public override void Load()
    {
        if (Mesh84.Model1C is not { } model) return;
        for (int i = 0; i < _buttonsC0.Length; i++)
        {
            // 00B85C3C
            var part = model.GetSubObjectByName(i switch { Exit => "exit", Go => "go", _ => "r_stack" });
            if (part is null) continue;
            EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(part, false);
            Add(_buttonsC0[i] = new EnbUiButtonGadget(part, in Layer88, 0x55, 3), i + 1);
            part.ReleaseRef();
        }
        for (int i = 0; i < Lines; i++) Add(_linesCC[i] = new EnbUiButtonGadget(Mesh84, $"desc{i:00}", in Layer88, 0x55, 3), FirstLine + i);
        _buttonsC0[Go]?.SetLocalizedTooltip("UI_REFINE\0"u8, "ICON_GO\0"u8);
        _buttonsC0[Stack]?.SetLocalizedTooltip("UI_REFINE\0"u8, "ICON_STACK\0"u8);
        var escape = new EnbInputEvent { Key = 0x1B };
        Keys4C.Add(in escape, 1);
        SliderB0 = new EnbSliderGadget(false, in Layer88);
        SliderB0.Attach(model, false, 1);
        Add(SliderB0, Bar);
        ComponentsB4 = AddSlots(model, 6, "TSM03A.E%02d", EnbInventoryWindowKind.ManufactureDisplay);
        TargetB8 = AddSlots(model, 1, "TSM03A.RESULT", EnbInventoryWindowKind.ManufactureSlot);
        var tutorial = model.GetSubObjectByName("tutorial");
        tutorial?.SetHidden(true);
        tutorial?.ReleaseRef();
    }

    private void Add(EnbGadget gadget, int id)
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

    /// <summary>vt+0x7C 005EC220(view, open) (RET 8; decompile): with its slots; the layer of the model stays as it was made.</summary>
    public override void SetView(EnbUiView? view, bool open)
    {
        SetViewBase(view, open);
        ComponentsB4?.SetView(view, open);
        TargetB8?.SetView(view, open);
    }

    /// <summary>vt+0x58 OpenRefineryTerminal 005EC270 (decompile), on its own layer: the server is told, the hold beside it, an empty list, the camera goes there. The list comes with the next update of the lab.</summary>
    public override void Open()
    {
        if (Mesh84.Model1C is not { } model) return;
        var sclient = Client40!.GetSClient()!;
        sclient.SendManufacturingMode(4);
        if (StateAE8 != 0) return;
        var sort = new EnbLocalInterfaceSort(this);
        try
        {
            StateAE8 = 2;
            _openedHoldAFC = sclient.PlayerWindows1284?.Open(0) ?? false;
            ChosenAF8 = -1;
            SliderB0!.SetRange(0f, Lines, true);
            FindFirst();
            var texts = EnbAttachedTexts.Instance!;
            texts.Add(model);
            DropTexts();
            Span<byte> name = stackalloc byte[0x20];
            for (int i = 0; i < Lines; i++)
            {
                name.Clear();
                var line = new EnbCrtSnprintf(name, "desc%02d_TSM03a\0"u8);
                line.Int(i);
                line.End();
                var text = texts.Hold(name, model);
                _textsF4[i] = text;
                if (_linesCC[i]?.Object30 is { } part) text.SetStaticSortLevel(part.GetStaticSortLevel() - 1);
                text.SetTextWidgetText("\0"u8, 0);
            }
            _stationAC?.GoToTerminal(2, "FE_COMP1");
            ComponentsB4!.Open();
            TargetB8!.Open();
            OpenMesh();
            ShowMoney();
            if (sclient.GetManufacturingLab0074BF80() is { } lab) _labAEC = lab;
            WaitsAF0 = ForChoice;
            ShowButtons();
            ShowLines();
            sclient.SendUiTrigger(0x1D);
        }
        finally { sort.Close(); }
    }

    /// <summary>vt+0x5C CloseRefineryTerminal 005EC570 (decompile). Unlike retail nothing is told for one that is closed already.</summary>
    public override void Close()
    {
        if (StateAE8 == 0) return;
        StateAE8 = 0;
        _stationAC?.LeaveTerminal(2);
        var sclient = Client40!.GetSClient()!;
        sclient.SendManufactureAction(Nothing);
        sclient.SendManufacturingMode(0);
        ComponentsB4!.Close();
        TargetB8!.Close();
        if (_openedHoldAFC) sclient.PlayerWindows1284?.Close(0, true);
        _labAEC = null;
        EnbAttachedTexts.Instance!.Remove(Mesh84.Model1C);
        CloseMesh();
        sclient.SendUiTrigger(0x1E);
    }

    private int? GetValidity(uint least)
    {
        var lab = Lab;
        return lab != null && lab->Validity.Property.State >= least ? (int)lab->Validity.Value : null;
    }

    /// <summary>vt+0x60 UpdateRefineryTerminal 005EC6D0 (decompile, the answer raw). The components of what was chosen are there: the way for them opens. The answer to what was begun is one of the four that end an attempt: it is a success,
    /// whichever it is, and the same thing is asked for again.</summary>
    public override void Step()
    {
        ShowNews();
        if (StepWaiting()) ShowButtons();
        FindFirst();
        base.Step();
    }

    // True: the buttons are looked at.
    private bool StepWaiting()
    {
        if (_timeAF4 != 0f)
        {
            var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
            _timeAF4 -= EnbX87.MulU32(dx8.TextureClock - dx8.PreviousTextureClock, 0.001f);
            if (_timeAF4 >= 0f) return false;
            _timeAF4 = 0f;
            ShowText(ResultText, "\0"u8);
            return true;
        }
        var lab = Lab;
        if (lab == null) return false;
        switch (WaitsAF0)
        {
            case ForNothing:
                return lab->Object.Property.State > 1;
            case ForComponents:
                if (lab->ManufactureComponents.Property.State <= 1) return false;
                WaitsAF0 = ForNothing;
                ShowButtons();
                if (!_cameOutAFD)
                {
                    Mesh84.QueueOwnAnimation(0, "tsm03a.tsm03a-1", 0, 0, 0, 0, -1);
                    _cameOutAFD = true;
                }
                return false;
            case ForResult:
                // 00846210: 0xE to 0x11.
                if (GetValidity(1) is not (>= 0xE and <= 0x11)) return false;
                WaitsAF0 = ForNothing;
                ShowText(ResultText, "Attempt Succeeded\0"u8);
                HasSucceeded = true;
                EnbBridgeInterfaceMesh.PlaySound("success_1.wav"u8);
                AskFor(_itemB00);
                return true;
            default:
                return false;
        }
    }

    /// <summary>vt+0x68 005EC990(id) (RET 4; decompile): 1 (and Escape) the player wants to go, 2 once, 3 all, 5 to 14 a line; each with its sound.</summary>
    public override bool OnAction(int id)
    {
        if (_timeAF4 != 0f) return true;
        _beganB05 = false;
        switch (id)
        {
            case Exit + 1:
                EnbBridgeInterfaceMesh.PlaySound("Roll_Select02b.wav"u8);
                _stationAC?.AskToLeave();
                return true;
            case Go + 1:
            case Stack + 1:
                EnbBridgeInterfaceMesh.PlaySound("manufacture_1.wav"u8);
                _beganB05 = true;
                Begin(id == Go + 1 ? Once : AllOfIt);
                return true;
            case >= FirstLine and < FirstLine + Lines:
                EnbBridgeInterfaceMesh.PlaySound("fontclick.wav"u8);
                Choose(id - FirstLine);
                return true;
            default:
                return false;
        }
    }

    // In line in 005EC990. Retail looks only whether the list has as many as the line's own number, and reads behind a list that ends above it.
    private void Choose(int line) => ChooseAt(FirstAE0 + line);

    private void ChooseAt(int place)
    {
        if (place >= CountAE4) return;
        ChosenAF8 = place;
        var lab = Lab;
        if (lab != null && lab->KnownFormula.Property.State != 0) AskFor(((EnbFormulaAuxData*)lab->KnownFormula.Begin[ChosenAF8])->ItemID.Value);
        ShowLines();
        ShowButtons();
    }

    // 005ECBB0(which, on, text) (RET 0xC; decompile), here for texts that are shown.
    private void ShowText(int which, ReadOnlySpan<byte> text)
    {
        var element = GetText(which);
        element.SetTextWidgetText(text, 0);
        element.SetHidden(false);
    }

    private EnbInterfaceTextElementRenderObj GetText(int which) => EnbAttachedTexts.Instance!.Get(which switch
    {
        CreditsText => "Credits_TSM03a\0"u8, GoText => "Go_TSM03a\0"u8, StackText => "Stack_TSM03a\0"u8, CostText => "Cost_TSM03a\0"u8, _ => "Result_TSM03a\0"u8,
    }, Mesh84.Model1C);

    // __ftol of the bar's value; in line in 005EC6D0, 005EDA10 and 005ED310.
    private void FindFirst()
    {
        int first = (int)EnbX87.Ftol(SliderB0!.Value_D4);
        if (FirstAE0 == first) return;
        FirstAE0 = first;
        ShowLines();
    }

    /// <summary>005ECE20 (decompile): the names of the lines, each cut to 0x3F, the chosen one in the other colour. Without a lab they stay.</summary>
    private void ShowLines()
    {
        var lab = Lab;
        if (lab == null) return;
        LitPlace = ChosenAF8;
        Span<byte> name = stackalloc byte[0x40];
        for (int i = 0; i < Lines; i++)
        {
            if (_textsF4[i] is not { } text) continue;
            name.Clear();
            if (FirstAE0 + i < CountAE4)
            {
                var full = NameOf(lab, FirstAE0 + i);
                full[..Math.Min(full.Length, name.Length - 1)].CopyTo(name);
            }
            text.SetTextWidgetText(name, 0);
            text.Byte4E4 = 1;
            text.SetActiveColour(ChosenAF8 == FirstAE0 + i);
        }
    }

    private static ReadOnlySpan<byte> NameOf(EnbManufacturingLabAuxData* lab, int place) => EnbGadget.TextOf(((EnbFormulaAuxData*)lab->KnownFormula.Begin[place])->ItemName.Value);

    private void Light(int which, int button, bool on)
    {
        _buttonsC0[button]?.SetEnabled(on);
        var text = GetText(which);
        text.Field2FC = on ? 1f : Dim;
        text.Byte4C5 = 0;
    }

    /// <summary>RefreshRefineryActionButtons 005ECEF0 (raw): it can begin when the lab says so and nothing is waited for; as often as it goes, when it goes more often than once, with that number.</summary>
    private void ShowButtons()
    {
        var lab = Lab;
        bool once = WaitsAF0 == ForNothing && GetValidity(1) == CanBegin;
        uint more = once && lab->AdditionalIterations.Property.State != 0 ? lab->AdditionalIterations.Value : 0;
        Light(GoText, Go, once);
        Light(StackText, Stack, more > 0);
        Span<byte> text = stackalloc byte[0x40];
        text.Clear();
        if (more > 0)
        {
            var line = new EnbCrtSnprintf(text, "Refine %d\0"u8);
            line.Int((int)more + 1);
            line.End();
        }
        else "Refine Stack"u8.CopyTo(text);
        GetText(StackText).SetTextWidgetText(text, 0);
        _buttonsC0[Exit]?.SetEnabled(true);
    }

    /// <summary>SendRefinerySetItemId 005ED530(kind of item) (RET 4; decompile): the server is asked for the components of that; not for -1.</summary>
    private void AskFor(int item)
    {
        if (item == -1) return;
        Client40!.GetSClient()!.SendRefineryItem(item);
        WaitsAF0 = ForComponents;
        _itemB00 = item;
    }

    /// <summary>RefineSelectedResourceOnce 005ED5F0 and RefineSelectedResourceStack 005ED800 (decompile): the same but for the number they send. Nothing without a chosen one.</summary>
    private void Begin(int action)
    {
        if (ChosenAF8 < 0) return;
        Client40!.GetSClient()!.SendManufactureAction(action);
        HasSucceeded = false;
        WaitsAF0 = ForResult;
        Light(GoText, Go, false);
        Light(StackText, Stack, false);
        GetText(StackText).SetTextWidgetText("Refine Stack\0"u8, 0);
    }

    /// <summary>PopulateRefineryFormulaList 005EDA10(formulas) (RET 4; decompile): up to the first one without a name; the one that was asked for is the chosen one, and the list goes as far as it must for that to be seen.</summary>
    private void ReadList(EnbManufacturingLabAuxData* lab)
    {
        ref var formulas = ref lab->KnownFormula;
        ListsRead++;
        CountAE4 = 0;
        ChosenAF8 = -1;
        for (int i = 0; i < formulas.End - formulas.Begin && !NameOf(lab, i).IsEmpty; i++)
        {
            CountAE4++;
            if (_itemB00 != -1 && _itemB00 == ((EnbFormulaAuxData*)formulas.Begin[i])->ItemID.Value) ChosenAF8 = i;
        }
        SliderB0!.SetRange(CountAE4, Lines, true);
        FindFirst();
        int first = (int)EnbX87.Ftol(SliderB0.Value_D4);
        if (ChosenAF8 < first) SliderB0.SetValue(ChosenAF8, false);
        else if (ChosenAF8 > first + Lines - 1) SliderB0.SetValue(ChosenAF8 - (Lines - 1), false);
        FindFirst();
    }

    private void ShowMoney(int which, long money)
    {
        Span<byte> text = stackalloc byte[EnbNumberText.Size];
        EnbNumberText.Write(money, false, text);
        ShowText(which, text);
    }

    private EnbAuxDataUInt64* FindMoney()
    {
        EnbAuxDataName name = default;
        name.Construct(s_money);
        return EnbAuxDataTrees.FindUInt64(Client40!.GetSClient()!.PlayerTree12C0, &name);
    }

    /// <summary>005EDCC0 (decompile): what the player has and what it costs, without commas; 0 without a valid number.</summary>
    private void ShowMoney()
    {
        var money = FindMoney();
        ShowMoney(CreditsText, money != null && money->Property.State != 0 ? (long)money->Value : 0);
        var lab = Lab;
        ShowMoney(CostText, lab != null && lab->NegotiatedCost.Property.State != 0 ? (long)lab->NegotiatedCost.Value : 0);
    }

    /// <summary>005EDFD0 (decompile): what is new: why it cannot be done (in the chat when the player chose something; after a try none is chosen any more), the money, the price, the list.</summary>
    private void ShowNews()
    {
        if (GetValidity(2) is { } validity && ReasonOf(validity) is { IsEmpty: false } why)
        {
            if (_beganB05) ChosenAF8 = -1;
            else SayWhy(why);
        }
        var money = FindMoney();
        if (money != null && money->Property.State > 1) ShowMoney(CreditsText, (long)money->Value);
        var lab = Lab;
        if (lab == null) return;
        if (lab->NegotiatedCost.Property.State > 1) ShowMoney(CostText, (long)lab->NegotiatedCost.Value);
        if (lab->KnownFormula.Property.State <= 1) return;
        ReadList(lab);
        ShowLines();
        if (WaitsAF0 == ForNothing) ShowButtons();
    }

    // "Unable to create X. Not qualified to refine item.." : with both full stops, as in retail.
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

    /// <summary>GetRefineryTargetItemName 005EE460(data, client) (cdecl; decompile): what is to come out; "Unknown Item" and a report without a list (line 0x2B7), without an item in it (0x2BC), or for one the client has not heard of (0x2BF).
    /// </summary>
    private ReadOnlySpan<byte> GetTargetName()
    {
        var lab = Lab;
        if (lab == null || lab->ManufactureTarget.Property.State == 0) return Unknown(0x00B81C80, 0x2B7);
        int id = ((EnbItemAuxData*)lab->ManufactureTarget.Begin[0])->ItemTemplateID.Value;
        if (id == -1) return Unknown(0x00B81C64, 0x2BC);
        return Client40!.FindItem((uint)id) is { } item ? item.Name14.Span : Unknown(0x00B81C50, 0x2BF);
    }

    private static ReadOnlySpan<byte> Unknown(uint text, int line)
    {
        EnbRetailReport.ReportFailIfTriggered(text, File, line);
        return "Unknown Item"u8;
    }

    /// <summary>005EE7F0(text, "Validity") (cdecl; decompile): why it cannot be done; nothing for what is none or an end.</summary>
    private static ReadOnlySpan<byte> ReasonOf(int validity) => validity switch
    {
        0 or (>= 0xD and <= 0x11) => default,
        4 => "Insufficient credits to refine item."u8,
        5 => "Missing required component(s)"u8,
        6 => "More empty cargo space required to refine item."u8,
        7 => "Not qualified to refine item."u8,
        8 => "Item too difficult to refine."u8,
        0xC => "You cannot refine an unique resource you already possess."u8,
        _ => "Unexpected error."u8,
    };
}
