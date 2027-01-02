using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The hold: twelve slots with a scroll bar, a choice of what kind of items is bright, two ways to sort, the credits (0x10C bytes, vtable 00AF4AD4; ui_pda_cargo.cpp, 005CF9B0..005D0D20; "raw" stands where it was
/// read). The way to the vault is there in a station only. Type: +0x10C.</summary>
public sealed unsafe class EnbCargoWindow : EnbInventoryWindow
{
    /// <summary>00B839B4: ui_pda_cargo.cpp.</summary>
    private const uint File = 0x00B839B4;
    private const uint NoModel = 0x00B7A284, NoClient = 0x00B7DB1C, NoSClient = 0x00B839F0;

    private const int Vault = 0xD, Equipment = 0xE, Sort = 0xF, Reverse = 0x10, Exit = 0x11, FilterList = 0x14, FilterChoice = 0x15;

    private static ReadOnlySpan<byte> LayoutFile => "fa_pdainv.ini\0"u8;
    private static ReadOnlySpan<byte> FilterOption => "Inv_Filter_Cargo"u8;
    private static ReadOnlySpan<byte> SortOption => "Inv_Sort_Cargo"u8;
    private static ReadOnlySpan<byte> ReverseOption => "Inv_Sort_Cargo_Reverse"u8;
    /// <summary>00B83834: the kinds of items.</summary>
    internal static ReadOnlySpan<byte> Kinds => "All\0Beams\0Missile Launchers\0Projectile Launchers\0Ammo\0Shields\0Reactors\0Engines\0Devices\0Components\0Resources\0Trade Goods\0"u8;
    private static readonly byte* s_money = EnbInternedText.Intern("Money"u8);

    /// <summary>+0xD0: the player's windows, not counted.</summary>
    private readonly IEnbPlayerWindows? _windowsD0;
    /// <summary>+0xD4: its model, counted.</summary>
    public EnbRenderObjClass? ModelD4 { get; private set; }
    /// <summary>+0xD8: the buttons: to the vault, to the equipment, sort, turn the order round (the same part with the right button), close.</summary>
    private readonly EnbUiButtonGadget?[] _buttonsD8 = new EnbUiButtonGadget?[5];
    /// <summary>+0xEC: which kind is bright, counted.</summary>
    public EnbComboBox? FilterEC { get; private set; }
    /// <summary>+0xF0: the scroll bar.</summary>
    public EnbInventorySliderGadget? SliderF0 { get; private set; }
    /// <summary>+0xF4: which of the three ways it was sorted; +0xF8: the other way round.</summary>
    public int SortF4 { get; private set; }
    public bool ReverseF8 { get; private set; }
    /// <summary>+0xFC: the kind that is bright.</summary>
    private EnbHeapString _kindFC;

    /// <summary>A button by its place in the row.</summary>
    public EnbUiButtonGadget? GetButton(int place) => _buttonsD8[place];
    /// <summary>+0xFC.</summary>
    public ReadOnlySpan<byte> KindFC => _kindFC.Span;

    /// <summary>ConstructInventoryView 005CF9B0(client, the player's windows) (RET 8; raw): what the options say. As in retail the way to sort is asked for as a yes or no, which it is not, so it is the first one each time.</summary>
    public EnbCargoWindow(IEnbInterfaceClient? client, IEnbPlayerWindows? windows) : base(client, EnbInventoryWindowKind.PdaCargo, 0x10C)
    {
        _windowsD0 = windows;
        _kindFC.Construct();
        if (client?.OptionsManager is { } options)
        {
            SortF4 = options.GetBoolean(SortOption) ? 1 : 0;
            ReverseF8 = options.GetBoolean(ReverseOption);
            EnbHeapString kind = default;
            kind.Construct();
            options.GetString(FilterOption, ref kind);
            _kindFC.Assign(in kind);
            kind.Destruct();
        }
        EnbInterfaceLayoutMap.Instance!.Load(EnbClientGameObject.Files!, LayoutFile);
    }

    /// <summary>vt+0 005CFCB0 -&gt; 005CFCE0 (decompile).</summary>
    protected override void Destruct()
    {
        EnbAttachedTexts.Instance?.Remove(ModelD4);
        EnbInterfaceLayoutMap.Instance?.Release(EnbClientGameObject.Files!, LayoutFile);
        SliderF0 = null;
        _kindFC.Destruct();
        FilterEC?.Release();
        FilterEC = null;
        ModelD4?.ReleaseRef();
        ModelD4 = null;
        base.Destruct();
    }

    /// <summary>vt+0x54 005CFE40 (raw): the model TSI04A with its texts, twelve slots, the buttons, the list of the kinds as a menu on the bone "filter", the text "Vault_inv" that goes with the first button, the scroll bar for four
    /// slots of a notch and three notches. No model (line 0x76) or no slots (line 0x81): reported, and nothing more.</summary>
    public override void Load()
    {
        base.Load();
        ModelD4 = EnbW3DAssetManager.Instance!.CreateRenderObj("TSI04A");
        if (ModelD4 is not { } model)
        {
            EnbRetailReport.ReportFailIfTriggered(NoModel, File, 0x76);
            return;
        }
        EnbAttachedTexts.Instance!.Add(model);
        Objects58.Add(model, null);
        if (!AddSlots(model, "TSI04A.C%02d", 12) || GetGadget(0) is not { } first)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B83994, File, 0x81);
            model.ReleaseRef();
            ModelD4 = null;
            return;
        }
        int sort = first.Sort0C;
        for (int i = 0; i < _buttonsD8.Length; i++)
        {
            // 00B83820
            var name = i switch { 0 => "BUTTON01\0"u8, 1 => "BUTTON02\0"u8, 2 or 3 => "BUTTON03\0"u8, _ => "EXIT\0"u8 };
            var part = model.GetSubObjectByName(i switch { 0 => "BUTTON01", 1 => "BUTTON02", 2 or 3 => "BUTTON03", _ => "EXIT" });
            EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(part, false);
            int id = Vault + i;
            var button = new EnbUiButtonGadget(part, id == Sort ? 5u : id == Reverse ? 0x50u : 0x55u, 3);
            _buttonsD8[i] = button;
            button.SetLocalizedTooltip("UI_PDA_CARGO\0"u8, name);
            button.SetSort(sort);
            part?.ReleaseRef();
            Gadgets64.Add(button, id, View48);
        }
        var filter = new EnbComboBox(this, Client40?.GetSClient(), model, "filter", FilterChoice, FilterList, 0x19, 12, "Combo01");
        FilterEC = filter;
        filter.JoinWindow(this);
        filter.Load();
        filter.AddAll(Kinds);
        filter.SelectText(_kindFC.Span);
        filter.SetMenu(true);
        filter.SetTitle("Filter\0"u8);
        SetKind(_kindFC.Span);
        _buttonsD8[0]!.SetTextElement(EnbAttachedTexts.Instance.Get("Vault_inv\0"u8, model));
        SliderF0 = new EnbInventorySliderGadget(this);
        SliderF0.SetSort(sort);
        SliderF0.Attach(model, true, 0);
        SliderF0.SetSlots(4, 3);
        Gadgets64.Add(SliderF0, 0x13, View48);
        AddBackground(model, 0xFFF);
    }

    /// <summary>vt+0x58 005D03E0 (raw): opened at the notch it was at; the way to the vault in the view of the station only. Reported: no model (line 0xB8), no client (0xB9), no sclient (0xBB).</summary>
    public override void Open()
    {
        if (ModelD4 is null)
        {
            EnbRetailReport.ReportFailIfTriggered(NoModel, File, 0xB8);
            return;
        }
        if (Client40 is not { } client)
        {
            EnbRetailReport.ReportFailIfTriggered(NoClient, File, 0xB9);
            return;
        }
        if (client.GetSClient() is not { } sclient)
        {
            EnbRetailReport.ReportFailIfTriggered(NoSClient, File, 0xBB);
            return;
        }
        if (Open7C) return;
        var sort = new EnbLocalInterfaceSort(this);
        try
        {
            float notch = SliderF0!.Value_D4;
            base.Open();
            SliderF0.SetValue(notch, false);
            bool station = sclient.IsStationView135C(View48);
            _buttonsD8[0]!.SetEnabled(station);
            _buttonsD8[0]!.SetHidden(!station);
            _buttonsD8[4]!.SetEnabled(true);
            ShowCredits(true);
            FilterEC!.Open();
            client.GetSClient()?.Gadgets1278?.BringToFront(Key);
        }
        finally { sort.Close(); }
    }

    /// <summary>vt+0x5C 005D05E0 (raw): the options are written, then it closes with the list.</summary>
    public override void Close()
    {
        if (!Open7C) return;
        if (Client40?.OptionsManager is { } options && EnbIniClass.WritingFiles is { } writing) options.Save(EnbClientGameObject.Files!, writing);
        FilterEC!.Close();
        base.Close();
    }

    /// <summary>vt+0x60 005D09B0 (raw). The list steps here too: once by its view, once more by this window, so it moves twice as fast as another one.</summary>
    public override void Step()
    {
        ShowCredits(false);
        FilterEC!.Step();
        base.Step();
    }

    /// <summary>vt+0x7C 005D09E0(view, open) (RET 8; decompile): another view only, for the list too.</summary>
    public override void SetView(EnbUiView? view, bool open)
    {
        if (view == View48) return;
        base.SetView(view, open);
        FilterEC?.SetView(view, open);
    }

    /// <summary>vt+0x68 005D0620(id) (RET 4; raw at both ends): each with its sound. A choice in the list goes into the options.</summary>
    public override bool OnAction(int id)
    {
        switch (id)
        {
            case Vault:
                Click();
                _windowsD0?.Toggle(3);
                return true;
            case Equipment:
                Click();
                _windowsD0?.Toggle(1);
                return true;
            case Sort:
                Click();
                SortItems(false);
                _buttonsD8[2]!.StopFlash();
                return true;
            case Reverse:
                Click();
                SortItems(true);
                _buttonsD8[3]!.StopFlash();
                return true;
            case Exit:
                Click();
                _windowsD0?.Close(0, true);
                return true;
            case FilterList:
                EnbBridgeInterfaceMesh.PlaySound("TextClick03.wav"u8);
                return true;
            case FilterChoice:
                EnbBridgeInterfaceMesh.PlaySound("TextClick03.wav"u8);
                var kind = FilterEC!.GetText(FilterEC.SelectedE0);
                fixed (byte* text = kind)
                {
                    _kindFC.Assign(text, (uint)kind.Length - 1);
                    if (_kindFC.Length == 0) return true;
                    if (Client40?.OptionsManager is { } options && options.FindString(FilterOption) is var option && option != null) option->Value.Assign(text, (uint)kind.Length - 1);
                }
                SetKind(_kindFC.Span);
                ShowSlotsB0();
                return true;
            default:
                return base.OnAction(id);
        }
    }

    private static void Click() => EnbBridgeInterfaceMesh.PlaySound("Roll_Select02b.wav"u8);

    private static EnbAuxDataUInt64* MoneyOf(EnbAuxDataObject* tree)
    {
        EnbAuxDataName name = default;
        name.Construct(s_money);
        return EnbAuxDataTrees.FindUInt64(tree, &name);
    }

    // ---- for the hold of the Modern UI, which stands for this window ----

    /// <summary>The player's credits; 0 without a valid number.</summary>
    internal static ulong CreditsOf(EnbAuxDataObject* tree)
    {
        var money = tree == null ? null : MoneyOf(tree);
        return money != null && money->Property.State != 0 ? money->Value : 0;
    }

    /// <summary>As the two buttons of the sort.</summary>
    internal void SortBy(bool reverse) => OnAction(reverse ? Reverse : Sort);

    /// <summary>As its button, without its sound.</summary>
    internal void CloseByPlayer() => _windowsD0?.Close(0, true);

    /// <summary>The name of one of the three ways to sort, from the options.</summary>
    internal string NameOfSort(int way)
    {
        if (Client40?.OptionsManager is not { } options) return "";
        Span<byte> text = stackalloc byte[0x40];
        EnbHeapString name = default;
        name.Construct();
        options.GetString(Name(text, "Inv_Sort%d_Name\0"u8, way), ref name);
        string said = System.Text.Encoding.Latin1.GetString(name.Span);
        name.Destruct();
        return said;
    }

    /// <summary>005D0A50(anew) (RET 4; raw): "Credits: 1,234,567", when it is new or for a window that opens; without a valid number a window that opens shows 0.</summary>
    private void ShowCredits(bool anew)
    {
        var money = MoneyOf(Client40!.GetSClient()!.PlayerTree12C0);
        long credits = 0;
        if (money != null && money->Property.State != 0) credits = (long)money->Value;
        if (!anew && (money == null || money->Property.State < 2)) return;
        Span<byte> text = stackalloc byte[9 + EnbNumberText.Size];
        "Credits: "u8.CopyTo(text);
        EnbNumberText.Write(credits, true, text[9..]);
        EnbAttachedTexts.Instance!.Get("Credits\0"u8, ModelD4).SetTextWidgetText(text, 0);
    }

    /// <summary>CycleCargoSortMode 005D0D20(the other way round) (thunk 00418692, RET 4; raw): the next of the three ways, or the same one backwards: the chat says so, the server is asked to do it, the options keep it. Without options
    /// nothing.</summary>
    private void SortItems(bool reverse)
    {
        if (Client40?.OptionsManager is not { } options || Client40.GetSClient()?.OwnLocks?.RefusesToSort(InventoryC0) == true) return;
        if (reverse) ReverseF8 = !ReverseF8;
        else SortF4 = (SortF4 + 1) % 3;
        SendSort(Client40, options, 1, SortF4, ReverseF8, ReverseF8 ? "Reverse Sorting Cargo by %s\0"u8 : "Sorting Cargo by %s\0"u8);
        if (reverse)
        {
            var option = options.FindBoolean(ReverseOption);
            if (option != null) option->Value = (byte)(ReverseF8 ? 1 : 0);
        }
        else
        {
            var option = options.FindInteger(SortOption);
            if (option != null) option->Value = SortF4;
        }
    }

    /// <summary>In line in 005D0D20 and in the vault's twin (00657E50): the options "Inv_Sort%d_Name", "..primary", "..secondary" and "..tertiary" of that way, each text cut to 0x40.</summary>
    internal static void SendSort(IEnbInterfaceClient client, EnbOptionsManager options, int inventory, int way, bool reverse, ReadOnlySpan<byte> said)
    {
        Span<byte> text = stackalloc byte[0x40];
        EnbHeapString name = default;
        name.Construct();
        options.GetString(Name(text, "Inv_Sort%d_Name\0"u8, way), ref name);
        int first = options.GetInteger(Name(text, "Inv_Sort%d_primary\0"u8, way));
        int second = options.GetInteger(Name(text, "Inv_Sort%d_secondary\0"u8, way));
        int third = options.GetInteger(Name(text, "Inv_Sort%d_tertiary\0"u8, way));
        text.Clear();
        var line = new EnbCrtSnprintf(text, said);
        line.Str(new ReadOnlySpan<byte>(name.CStr(), (int)name.Length + 1));
        line.End();
        name.Destruct();
        text[0x3F] = 0;
        fixed (byte* p = text) client.GetSClient()!.AddChatMessage(0, p, false);
        client.SendInventorySort(inventory, first, second, third, reverse);
    }

    private static ReadOnlySpan<byte> Name(Span<byte> into, ReadOnlySpan<byte> format, int way)
    {
        into.Clear();
        var name = new EnbCrtSnprintf(into, format);
        name.Int(way);
        return into[..name.End()];
    }
}
