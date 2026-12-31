using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The view of a station (sbaseview.cpp, 0069D930..0069F8F0) as the windows at its terminals use it: <see cref="EnbStationView"/>.</summary>
public interface IEnbStationTerminals
{
    /// <summary>0069D9D0(kind, model): a model in one of the view's scenes: 2 with "FE_COMP1" is the picture behind the window, in the place of the room (0069DC40).</summary>
    void GoToTerminal(int kind, string model);
    /// <summary>0069D930(kind): it goes (0069DC60 with 2).</summary>
    void LeaveTerminal(int kind);
    /// <summary>0069F440: byte +0x1B0: the player wants to go; the view closes the window.</summary>
    void AskToLeave();
}

/// <summary>The terminal where things are analysed and dismantled (0x11C bytes, vtable 00AEF120, model TSM02A; ui_analyze.cpp, 005435D0..00546540; "raw" stands where it was read): what is laid on it, what comes out, six components, what
/// it costs and how likely it works. All of it is in the data of the manufacturing lab, and the server does it. (From 00546A80 on another file begins, the character's window.) Type: base +0xAC, +0x11C.</summary>
public sealed unsafe class EnbAnalyzeWindow : EnbMeshWindow
{
    /// <summary>00B7996C: ui_analyze.cpp.</summary>
    private const uint File = 0x00B7996C;

    private const int Exit = 0, Category = 1, Go = 4, Clear = 5;
    /// <summary>The texts of the window, 00B7967C.</summary>
    private const int GoText = 1, CostText = 3, ChanceText = 4, CriticalText = 5, AttemptText = 6, ResultText = 7, SuccessTitle = 8, CriticalTitle = 9;
    /// <summary>"Mode" of the lab: 2 analyse, 3 dismantle. "Validity": 0xD it can begin; 0xE to 0x11 how it went; the others say why it cannot.</summary>
    private const int Analyses = 2, Dismantles = 3, CanBegin = 0xD, Failed = 0xE, Damaged = 0xF, Succeeded = 0x10, Critical = 0x11;
    /// <summary>What the packet of the lab says: 0 all away, 1 once more with the same, 2 begin.</summary>
    private const int Nothing = 0, Again = 1, Begin = 2;
    /// <summary>00AEF0EC: as long as a result is shown, in seconds.</summary>
    private const float Shown = 2f;

    private static ReadOnlySpan<byte> LayoutFile => "FA_TSM02A.INI\0"u8;

    /// <summary>+0xAC: a second copy of the layer, for the buttons.</summary>
    private EnbRenderLayer _layerAC = new();
    /// <summary>+0xD0: the view it is in, as the station.</summary>
    private readonly IEnbStationTerminals? _stationD0;
    /// <summary>+0xD4: the components; +0xD8: what is laid on it; +0xDC: what is laid over it. Counted.</summary>
    public EnbPartsInventoryWindow? ComponentsD4 { get; private set; }
    public EnbPartsInventoryWindow? TargetD8 { get; private set; }
    public EnbPartsInventoryWindow? OverrideDC { get; private set; }
    /// <summary>+0xE4: close, the kind of the thing in three pictures, go, all away. (+0xE0 is set by nothing.)</summary>
    private readonly EnbUiButtonGadget?[] _buttonsE4 = new EnbUiButtonGadget?[6];
    /// <summary>+0xFC: the frames of the three pictures, counted.</summary>
    private readonly EnbRenderObjClass?[] _framesFC = new EnbRenderObjClass?[3];
    /// <summary>+0x108: 0 closed, 2 open.</summary>
    public int State108 { get; private set; }
    /// <summary>+0x10C: the lab whose data it shows. Retail keeps the address of the data, which can be gone; here the object is asked for it.</summary>
    private EnbClientGameObject? _lab10C;
    /// <summary>+0x110: it is told to begin, and the answer is not there.</summary>
    public bool Works110 { get; private set; }
    /// <summary>+0x114: the seconds until the result goes, 0 none.</summary>
    public float Time114 { get; private set; }
    /// <summary>+0x118: it opened the hold, and closes it again.</summary>
    private bool _openedHold118;

    /// <summary>A button by its place.</summary>
    public EnbUiButtonGadget? GetButton(int place) => _buttonsE4[place];
    /// <summary>The frame of a picture.</summary>
    public EnbRenderObjClass? GetFrame(int place) => _framesFC[place];

    /// <summary>For Next's own window over this one: how the last attempt went ("Validity") and which it was ("Mode"), as long as it is shown; 0 none. With all back in the hold it goes at once.</summary>
    internal (int Validity, int Mode) Outcome { get; private set; }

    internal EnbManufacturingLabAuxData* Lab => _lab10C is { } lab ? (EnbManufacturingLabAuxData*)lab.AuxDataTree : null;

    /// <summary>005435D0(view, layer) (RET 8; decompile).</summary>
    public EnbAnalyzeWindow(EnbUiView view, in EnbRenderLayer layer) : base(new EnbBridgeInterfaceMesh("TSM02A", 1), view, in layer, 0x11C)
    {
        _layerAC.Assign(in layer);
        _stationD0 = view as IEnbStationTerminals;
        EnbInterfaceLayoutMap.Instance!.Load(EnbClientGameObject.Files!, LayoutFile);
    }

    /// <summary>vt+0 00543790 -> 005437C0 (decompile): still open is asserted (00B79954, line 0x74).</summary>
    protected override void Destruct()
    {
        if (State108 != 0) EnbRetailReport.ReportAssertionFailure(0x00B79954, File, 0x74);
        for (int i = 0; i < 3; i++)
        {
            _framesFC[i]?.ReleaseRef();
            _framesFC[i] = null;
        }
        ComponentsD4?.Release();
        TargetD8?.Release();
        OverrideDC?.Release();
        ComponentsD4 = TargetD8 = OverrideDC = null;
        EnbInterfaceLayoutMap.Instance?.Release(EnbClientGameObject.Files!, LayoutFile);
        _layerAC.Release();
        base.Destruct();
    }

    /// <summary>vt+0x54 005439F0 (decompile): the buttons, Escape for the first of them, the slots "TSM02A.E00" to "E05", "TSM02A.RESULT" and "TSM02A.OVER" in the same view, and the frames, which are not shown. Without its model nothing,
    /// where retail reads through a null.</summary>
    public override void Load()
    {
        if (Mesh84.Model1C is not { } model) return;
        for (int i = 0; i < _buttonsE4.Length; i++)
        {
            // 00B79664
            var part = model.GetSubObjectByName(i switch { 0 => "exit", 1 => "item00", 2 => "cat00", 3 => "sub00", 4 => "go", _ => "inv" });
            EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(part, false);
            var button = new EnbUiButtonGadget(part, in _layerAC, 0x55, 3);
            _buttonsE4[i] = button;
            Gadgets64.Add(button, i + 1, View48);
            AddMeshGadget(button);
            part?.ReleaseRef();
        }
        _buttonsE4[Go]!.SetLocalizedTooltip("UI_ANALYZE\0"u8, "ICON_GO\0"u8);
        _buttonsE4[Clear]!.SetLocalizedTooltip("UI_ANALYZE\0"u8, "ICON_INV\0"u8);
        var escape = new EnbInputEvent { Key = 0x1B };
        Keys4C.Add(in escape, 1);
        ComponentsD4 = AddSlots(model, 6, "TSM02A.E%02d", EnbInventoryWindowKind.ManufactureDisplay);
        TargetD8 = AddSlots(model, 1, "TSM02A.RESULT", EnbInventoryWindowKind.ManufactureSlot);
        OverrideDC = AddSlots(model, 1, "TSM02A.OVER", EnbInventoryWindowKind.ManufacturingOverride);
        for (int i = 0; i < 3; i++)
        {
            _framesFC[i] = model.GetSubObjectByName(i switch { 0 => "item00f", 1 => "cat00f", _ => "sub00f" });
            _framesFC[i]?.SetHidden(true);
        }
        var tutorial = model.GetSubObjectByName("tutorial");
        tutorial?.SetHidden(true);
        tutorial?.ReleaseRef();
    }

    private EnbPartsInventoryWindow AddSlots(EnbRenderObjClass model, int count, string format, EnbInventoryWindowKind kind)
    {
        var slots = new EnbPartsInventoryWindow(Client40?.GetSClient(), model, count, format, kind);
        slots.Load();
        slots.SetView(View48, false);
        return slots;
    }

    /// <summary>vt+0x7C 00544020(view, open) (RET 8; decompile): with its slots; the layer of the model stays as it was made.</summary>
    public override void SetView(EnbUiView? view, bool open)
    {
        SetViewBase(view, open);
        ComponentsD4?.SetView(view, open);
        TargetD8?.SetView(view, open);
        OverrideDC?.SetView(view, open);
    }

    /// <summary>vt+0x58 OpenAnalysisDismantleTerminal 00544090 (decompile), on its own layer: the server is told, the camera goes there, the hold beside it. What it shows first is still of the lab it had the last time.</summary>
    public override void Open()
    {
        if (Mesh84.Model1C is not { } model) return;
        var sort = new EnbLocalInterfaceSort(this);
        try
        {
            var sclient = Client40!.GetSClient()!;
            sclient.SendManufacturingMode(2);
            if (State108 != 0) return;
            State108 = 2;
            _openedHold118 = sclient.PlayerWindows1284?.Open(0) ?? false;
            EnbAttachedTexts.Instance!.Add(model);
            ShowState();
            _stationD0?.GoToTerminal(2, "FE_COMP1");
            ComponentsD4!.Open();
            TargetD8!.Open();
            OverrideDC!.Open();
            OpenMesh();
            ShowNumbers();
            if (sclient.GetManufacturingLab0074BF80() is { } lab) _lab10C = lab;
            for (int i = 0; i < 3; i++) _buttonsE4[Category + i]!.SetEnabled(false);
            sclient.SendUiTrigger(0x19);
        }
        finally { sort.Close(); }
    }

    /// <summary>vt+0x5C CloseAnalysisDismantleTerminal 00544270 (decompile).</summary>
    public override void Close()
    {
        if (State108 != 2) return;
        State108 = 0;
        var sclient = Client40!.GetSClient()!;
        sclient.SendManufactureAction(Nothing);
        HidePictures();
        sclient.SendManufacturingMode(0);
        _stationD0?.LeaveTerminal(2);
        ComponentsD4!.Close();
        TargetD8!.Close();
        OverrideDC!.Close();
        if (_openedHold118) sclient.PlayerWindows1284?.Close(0, true);
        EnbAttachedTexts.Instance!.Remove(Mesh84.Model1C);
        CloseMesh();
        sclient.SendUiTrigger(0x1A);
    }

    private int? GetValidity(uint least)
    {
        var lab = Lab;
        return lab != null && lab->Validity.Property.State >= least ? (int)lab->Validity.Value : null;
    }

    private int? GetMode()
    {
        var lab = Lab;
        return lab != null && lab->Mode.Property.State != 0 ? (int)lab->Mode.Value : null;
    }

    private void SetDrags(bool on)
    {
        TargetD8?.SetDrags(on);
        OverrideDC?.SetDrags(on);
    }

    /// <summary>vt+0x60 UpdateAnalysisDismantleTerminal 005443F0 (raw at its start, else decompile): a result is shown for two seconds; then what was damaged is tried once more. The answer to what was begun: how it went, with a sound; what was
    /// analysed shows its kind. An answer that is none of them is asserted (00B6E944, line 0x17D).</summary>
    public override void Step()
    {
        ShowNewNumbers();
        if (Time114 != 0f) StepResult();
        else if (!Works110)
        {
            var lab = Lab;
            if (lab != null && lab->Object.Property.State > 1) ShowState();
        }
        else TakeAnswer();
        if (GetValidity(2) is not null)
        {
            ShowState();
            ShowFailure();
        }
        base.Step();
    }

    private void StepResult()
    {
        var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
        Time114 -= EnbX87.MulU32(dx8.TextureClock - dx8.PreviousTextureClock, 0.001f);
        if (!(Time114 < 0f)) return;
        Time114 = 0f;
        Outcome = default;
        ShowText(AttemptText, "\0"u8);
        ShowText(ResultText, "\0"u8);
        if (!Works110) SetDrags(true);
        if (GetValidity(1) == Damaged) Client40!.GetSClient()!.SendManufactureAction(Again);
    }

    private void TakeAnswer()
    {
        if (GetValidity(1) is not { } validity || validity == CanBegin) return;
        Works110 = false;
        Time114 = Shown;
        ShowState();
        if (GetMode() is not { } mode) return;
        bool good = validity is Succeeded or Critical;
        if (!good && validity is not (Failed or Damaged))
        {
            EnbRetailReport.ReportAssertionFailure(0x00B6E944, File, 0x17D);
            return;
        }
        Outcome = (validity, mode);
        ShowText(AttemptText, validity switch { Failed => "Attempt Failed\0"u8, Damaged => "Attempt Failed.  Item Damaged\0"u8, Succeeded => "Attempt Succeeded\0"u8, _ => "Critical Success!\0"u8 });
        ShowText(ResultText, !good ? "\0"u8 : mode == Analyses ? "Formula Added\0"u8 : "Target Dismantled\0"u8);
        if (good && mode == Analyses) ShowKind();
        EnbBridgeInterfaceMesh.PlaySound(good ? "success_1.wav"u8 : "failure_1.wav"u8);
    }

    /// <summary>vt+0x68 00544BB0(id) (RET 4; raw): nothing while it works. 1 (and Escape) the player wants to go, 5 begin, 6 all away; each with its sound.</summary>
    public override bool OnAction(int id)
    {
        if (Works110) return false;
        switch (id - 1)
        {
            case Exit:
                EnbBridgeInterfaceMesh.PlaySound("Roll_Select02b.wav"u8);
                _stationD0?.AskToLeave();
                return true;
            case Go:
                EnbBridgeInterfaceMesh.PlaySound("analyze_1.wav"u8);
                Start();
                return true;
            case Clear:
                // 00545D30
                EnbBridgeInterfaceMesh.PlaySound("Roll_Select02b.wav"u8);
                Client40!.GetSClient()!.SendManufactureAction(Nothing);
                Outcome = default;
                HidePictures();
                return true;
            default:
                return false;
        }
    }

    // 00544C50(which, on, text) (RET 0xC; decompile), here for texts that are shown. No text (null) is a space.
    private void ShowText(int which, ReadOnlySpan<byte> text)
    {
        var element = EnbAttachedTexts.Instance!.Get(which switch
        {
            GoText => "Go_tsm02a\0"u8, CostText => "Cost_tsm02a\0"u8, ChanceText => "Chance_tsm02a\0"u8, CriticalText => "Critical_tsm02a\0"u8, AttemptText => "Attempt_tsm02a\0"u8,
            ResultText => "Result_tsm02a\0"u8, SuccessTitle => "Succ_tsm02a\0"u8, _ => "Crit_tsm02a\0"u8,
        }, Mesh84.Model1C);
        element.SetTextWidgetText(text, 0);
        element.SetHidden(false);
    }

    private void ShowMoney(ulong money)
    {
        Span<byte> text = stackalloc byte[EnbNumberText.Size];
        EnbNumberText.Write((long)money, false, text);
        ShowText(CostText, text);
    }

    private void ShowPercent(int which, float value)
    {
        Span<byte> text = stackalloc byte[0x40];
        text.Clear();
        var line = new EnbCrtSnprintf(text, "%1.0f%%\0"u8);
        line.Float(value * 100f);
        line.End();
        ShowText(which, text);
    }

    /// <summary>00544D80 (raw at the first percentage, else decompile): the price without commas, how likely it works and how likely it works very well; 0 without a valid number.</summary>
    private void ShowNumbers()
    {
        var lab = Lab;
        ShowMoney(lab != null && lab->NegotiatedCost.Property.State != 0 ? lab->NegotiatedCost.Value : 0);
        ShowPercent(ChanceText, lab != null && lab->SuccessProbability.Property.State != 0 ? lab->SuccessProbability.Value : 0f);
        ShowPercent(CriticalText, lab != null && lab->CriticalSuccessProbability.Property.State != 0 ? lab->CriticalSuccessProbability.Value : 0f);
    }

    /// <summary>00545190 (decompile): the same for what is new, and the chat says why it cannot be done.</summary>
    private void ShowNewNumbers()
    {
        var lab = Lab;
        if (lab == null) return;
        if (lab->NegotiatedCost.Property.State > 1) ShowMoney(lab->NegotiatedCost.Value);
        if (lab->SuccessProbability.Property.State > 1) ShowPercent(ChanceText, lab->SuccessProbability.Value);
        if (lab->CriticalSuccessProbability.Property.State > 1) ShowPercent(CriticalText, lab->CriticalSuccessProbability.Value);
        if (GetValidity(2) is not { } validity) return;
        var why = validity switch
        {
            1 => "Item may not be analyzed, dismantled or manufactured.\0"u8,
            2 => "Item may not be dismantled.\0"u8,
            4 => "Insufficient credits to analyze or dismantle item.\0"u8,
            6 => "More empty cargo space required to dismantle item.\0"u8,
            7 => "Not qualified to analyze or dismantle this item.\0"u8,
            8 => "Item too difficult to analyze or dismantle.\0"u8,
            0xC => "Dismantling may result in a duplicate unique item.\0"u8,
            _ => default,
        };
        if (why.IsEmpty) return;
        fixed (byte* text = why) Client40!.GetSClient()!.AddChatMessage(0x11, text, false);
    }

    /// <summary>00546000 (decompile): the pictures of the kind and their frames away.</summary>
    private void HidePictures()
    {
        for (int i = 0; i < 3; i++)
        {
            _buttonsE4[Category + i]!.SetHidden(true);
            _framesFC[i]?.SetHidden(true);
        }
    }

    private void ShowTitles(bool analyses)
    {
        ShowText(SuccessTitle, analyses ? "Success:\0"u8 : "Recover One:\0"u8);
        ShowText(CriticalTitle, analyses ? "Critical:\0"u8 : "Recover All:\0"u8);
    }

    /// <summary>00545610 (raw at its start, else decompile): what the button says and whether it can be used. Without a lab, or with one that says nothing yet, it is off.</summary>
    private void ShowState()
    {
        _buttonsE4[Clear]!.SetEnabled(true);
        _buttonsE4[Exit]!.SetEnabled(true);
        HidePictures();
        if (GetValidity(1) is not { } validity)
        {
            _buttonsE4[Go]!.SetEnabled(false);
            ShowText(GoText, "\0"u8);
            return;
        }
        bool analyses = GetMode() == Analyses;
        ShowTitles(analyses);
        ShowText(GoText, validity == CanBegin ? analyses ? "Analyze\0"u8 : "Dismantle\0"u8 : validity == Damaged ? "Retry\0"u8 : default);
        _buttonsE4[Go]!.SetEnabled(validity == CanBegin);
    }

    /// <summary>ExecuteCurrentAnalyzeOrDismantle 005458B0 (decompile): the server is told to begin; until its answer nothing can be moved or pressed.</summary>
    private void Start()
    {
        Works110 = true;
        Outcome = default;
        Time114 = Shown;
        SetDrags(false);
        int? mode = GetMode();
        if (mode is Analyses or Dismantles)
        {
            ShowText(AttemptText, mode == Analyses ? "Analyzing Target\0"u8 : "Dismantling Target\0"u8);
            ShowTitles(mode == Analyses);
        }
        Client40!.GetSClient()!.SendManufactureAction(Begin);
        HidePictures();
        _buttonsE4[Go]!.SetEnabled(false);
        ShowText(GoText, "\0"u8);
    }

    /// <summary>00545E40 (raw at the search, else decompile): where the lab has the kind of the thing: the pictures of the first kind, the second and the third.</summary>
    private void ShowKind()
    {
        var lab = Lab;
        if (lab == null || lab->CurrentItemCategory.Property.State == 0 || lab->PrimaryCategories.Property.State == 0) return;
        ref var firsts = ref lab->PrimaryCategories;
        for (int a = 0; a < firsts.End - firsts.Begin; a++)
        {
            ref var seconds = ref ((EnbPrimaryCategoryAuxData*)firsts.Begin[a])->Categories;
            for (int b = 0; b < seconds.End - seconds.Begin; b++)
            {
                ref var thirds = ref ((EnbCategoryAuxData*)seconds.Begin[b])->Subcategories;
                for (int c = 0; c < thirds.End - thirds.Begin; c++)
                {
                    if (((EnbSubcategoryAuxData*)thirds.Begin[c])->ID.Value != lab->CurrentItemCategory.Value) continue;
                    ShowPicture(0, a, -1, -1);
                    ShowPicture(1, a, b, -1);
                    ShowPicture(2, a, b, c);
                    return;
                }
            }
        }
    }

    /// <summary>005461C0(which, a, b, c) (RET 0x10; raw): the picture "IM_%d%d%d.tga" with the tooltip "ICON_%d%d%d" of the section UI_MANUFACTURE, by as many numbers as it is deep; one that is not installed is not shown.</summary>
    private void ShowPicture(int which, int a, int b, int c)
    {
        Span<byte> tooltip = stackalloc byte[0x40];
        tooltip.Clear();
        var line = new EnbCrtSnprintf(tooltip, which switch { 0 => "ICON_%d\0"u8, 1 => "ICON_%d%d\0"u8, _ => "ICON_%d%d%d\0"u8 });
        line.Int(a);
        if (which > 0) line.Int(b);
        if (which > 1) line.Int(c);
        line.End();
        var button = _buttonsE4[Category + which]!;
        button.Flags2C &= ~0x40u;
        button.SetLocalizedTooltip("UI_MANUFACTURE\0"u8, tooltip);
        var texture = EnbW3DAssetManager.Instance!.GetTexture(which switch { 0 => $"IM_{a}.tga", 1 => $"IM_{a}{b}.tga", _ => $"IM_{a}{b}{c}.tga" }, 0, 0, true);
        bool there = false;
        if (texture is not null)
        {
            if (!texture.Loaded) texture.LoadForeground();
            there = !ReferenceEquals(texture.Surface, texture.Dx8.MissingTexture); // 0094BAD0
        }
        if (there) EnbClientAvatarObject.ReplaceMaterialTexture(button.Object30, texture, 0);
        button.SetEnabled(there);
        button.SetHidden(!there);
        _framesFC[which]?.SetHidden(!there);
        texture?.ReleaseRef();
    }

    /// <summary>00546090 (decompile): what the server says went wrong, for two seconds, in which nothing can be moved.</summary>
    private void ShowFailure()
    {
        var lab = Lab;
        if (lab == null || lab->FailureMessage.Property.State == 0) return;
        var text = EnbGadget.TextOf(lab->FailureMessage.Value);
        if (text.IsEmpty) return;
        ShowText(ResultText, new ReadOnlySpan<byte>(lab->FailureMessage.Value, text.Length + 1));
        Time114 = Shown;
        SetDrags(false);
    }
}
