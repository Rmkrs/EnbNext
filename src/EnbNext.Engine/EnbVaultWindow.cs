using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The vault: thirty-six slots with a scroll bar, a choice of what kind of items is bright, two ways to sort (0xFC bytes, vtable 00AF92F0; ui_vault.cpp, 00656FF0..00658060; "raw" stands where it was read). It is a twin of the
/// hold (<see cref="EnbCargoWindow"/>), without the credits, and the player's windows open it in a station. Type: +0xFC.</summary>
public sealed unsafe class EnbVaultWindow : EnbInventoryWindow
{
    /// <summary>00B8C3B0: ui_vault.cpp.</summary>
    private const uint File = 0x00B8C3B0;
    private const uint NoModel = 0x00B7A284;

    private const int Exit = 0x25, Sort = 0x26, Reverse = 0x27, FilterList = 0x2A, FilterChoice = 0x2B;

    private static ReadOnlySpan<byte> LayoutFile => "fa_vault00a.ini\0"u8;
    private static ReadOnlySpan<byte> FilterOption => "Inv_Filter_Vault"u8;
    private static ReadOnlySpan<byte> SortOption => "Inv_Sort_Vault"u8;
    private static ReadOnlySpan<byte> ReverseOption => "Inv_Sort_Vault_Reverse"u8;

    /// <summary>+0xD0: its model, counted.</summary>
    public EnbRenderObjClass? ModelD0 { get; private set; }
    /// <summary>+0xD4: the buttons: close, sort, turn the order round (the same part with the right button).</summary>
    private readonly EnbUiButtonGadget?[] _buttonsD4 = new EnbUiButtonGadget?[3];
    /// <summary>+0xE0: which kind is bright, counted.</summary>
    public EnbComboBox? FilterE0 { get; private set; }
    /// <summary>The scroll bar; retail keeps no address of it.</summary>
    public EnbInventorySliderGadget? Slider { get; private set; }
    /// <summary>+0xE4: which of the three ways it was sorted; +0xE8: the other way round.</summary>
    public int SortE4 { get; private set; }
    public bool ReverseE8 { get; private set; }
    /// <summary>+0xEC: the kind that is bright.</summary>
    private EnbHeapString _kindEC;

    /// <summary>A button by its place in the row.</summary>
    public EnbUiButtonGadget? GetButton(int place) => _buttonsD4[place];
    /// <summary>Not in the original client: it is open in space, where it is only looked at (<see cref="EnbInventoryTransaction.IsShut"/>).</summary>
    internal bool IsOnlyLookedAt => EnbInventoryTransaction.IsShut(Client40?.GetSClient(), InventoryC0, InventoryC0);

    /// <summary>Nothing is taken out of it or put into it then.</summary>
    internal override bool IsDragged => base.IsDragged && !IsOnlyLookedAt;

    /// <summary>For Next's own window over it: as the two buttons of the sort.</summary>
    internal void SortBy(bool reverse) => OnAction(reverse ? Reverse : Sort);

    /// <summary>+0xEC.</summary>
    public ReadOnlySpan<byte> KindEC => _kindEC.Span;

    /// <summary>ConstructVaultView 00656FF0(client) (RET 4; decompile): what the options say; the way to sort is asked for as a yes or no, as in the hold.</summary>
    public EnbVaultWindow(IEnbInterfaceClient? client) : base(client, EnbInventoryWindowKind.PlayerVault, 0xFC)
    {
        _kindEC.Construct();
        if (client?.OptionsManager is { } options)
        {
            SortE4 = options.GetBoolean(SortOption) ? 1 : 0;
            ReverseE8 = options.GetBoolean(ReverseOption);
            EnbHeapString kind = default;
            kind.Construct();
            options.GetString(FilterOption, ref kind);
            _kindEC.Assign(in kind);
            kind.Destruct();
        }
        EnbInterfaceLayoutMap.Instance!.Load(EnbClientGameObject.Files!, LayoutFile);
    }

    /// <summary>vt+0 006572C0 -&gt; 006572F0 (decompile).</summary>
    protected override void Destruct()
    {
        EnbAttachedTexts.Instance?.Remove(ModelD0);
        EnbInterfaceLayoutMap.Instance?.Release(EnbClientGameObject.Files!, LayoutFile);
        Slider = null;
        _kindEC.Destruct();
        FilterE0?.Release();
        FilterE0 = null;
        ModelD0?.ReleaseRef();
        ModelD0 = null;
        base.Destruct();
    }

    /// <summary>vt+0x54 00657430 (raw at its end): the model VAULT00 with its texts, thirty-six slots, the buttons, the list of the kinds as a menu on the bone "filter", the scroll bar for six slots of a notch and six notches. No model
    /// (line 0x73) or no slots (line 0x7E): reported, and nothing more.</summary>
    public override void Load()
    {
        base.Load();
        ModelD0 = EnbW3DAssetManager.Instance!.CreateRenderObj("VAULT00");
        if (ModelD0 is not { } model)
        {
            EnbRetailReport.ReportFailIfTriggered(NoModel, File, 0x73);
            return;
        }
        EnbAttachedTexts.Instance!.Add(model);
        Objects58.Add(model, null);
        if (!AddSlots(model, "VAULT00.C%02d", 0x24) || GetGadget(0) is not { } first)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B83994, File, 0x7E);
            model.ReleaseRef();
            ModelD0 = null;
            return;
        }
        int sort = first.Sort0C;
        for (int i = 0; i < _buttonsD4.Length; i++)
        {
            // 00B8C2EC
            var part = model.GetSubObjectByName(i == 0 ? "EXIT" : "BUTTON01");
            EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(part, false);
            int id = Exit + i;
            var button = new EnbUiButtonGadget(part, id == Sort ? 5u : id == Reverse ? 0x50u : 0x55u, 3);
            _buttonsD4[i] = button;
            button.SetLocalizedTooltip("UI_VAULT\0"u8, i == 0 ? "EXIT\0"u8 : "BUTTON01\0"u8);
            button.SetSort(sort);
            part?.ReleaseRef();
            Gadgets64.Add(button, id, View48);
        }
        var filter = new EnbComboBox(this, Client40?.GetSClient(), model, "filter", FilterChoice, FilterList, 0x19, 12, "Combo01");
        FilterE0 = filter;
        filter.JoinWindow(this);
        filter.Load();
        filter.AddAll(EnbCargoWindow.Kinds);
        filter.SelectText(_kindEC.Span);
        filter.SetMenu(true);
        filter.SetTitle("Filter\0"u8);
        SetKind(_kindEC.Span);
        Slider = new EnbInventorySliderGadget(this);
        Slider.SetSort(sort);
        Slider.Attach(model, false, 0);
        Slider.SetSlots(6, 6);
        Gadgets64.Add(Slider, 0x29, View48);
        AddBackground(model, 0xFFF);
    }

    /// <summary>vt+0x58 00657970 (decompile): no model: reported (line 0xB0).</summary>
    public override void Open()
    {
        if (ModelD0 is null)
        {
            EnbRetailReport.ReportFailIfTriggered(NoModel, File, 0xB0);
            return;
        }
        if (Open7C) return;
        base.Open();
        FilterE0!.Open();
        Client40?.GetSClient()?.Gadgets1278?.BringToFront(Key);
    }

    /// <summary>vt+0x5C 006579F0 (decompile): the options are written, then it closes with the list.</summary>
    public override void Close()
    {
        if (!Open7C) return;
        if (Client40?.OptionsManager is { } options && EnbIniClass.WritingFiles is { } writing) options.Save(EnbClientGameObject.Files!, writing);
        FilterE0!.Close();
        base.Close();
    }

    /// <summary>vt+0x60 00657A30 (decompile). The list steps here too, as in the hold.</summary>
    public override void Step()
    {
        FilterE0!.Step();
        base.Step();
    }

    /// <summary>vt+0x7C 00657A60(view, open) (RET 8; decompile): another view only, for the list too.</summary>
    public override void SetView(EnbUiView? view, bool open)
    {
        if (view == View48) return;
        base.SetView(view, open);
        FilterE0?.SetView(view, open);
    }

    /// <summary>vt+0x68 00657AA0(id) (RET 4; decompile): closed without a sound and by itself, not through the player's windows. A choice in the list goes into the options.</summary>
    public override bool OnAction(int id)
    {
        switch (id)
        {
            case Exit:
                Close();
                return true;
            case Sort:
            case Reverse:
                EnbBridgeInterfaceMesh.PlaySound("Roll_Select02b.wav"u8);
                SortItems(id == Reverse);
                _buttonsD4[id - Exit]!.StopFlash();
                return true;
            case FilterList:
                EnbBridgeInterfaceMesh.PlaySound("TextClick03.wav"u8);
                return true;
            case FilterChoice:
                EnbBridgeInterfaceMesh.PlaySound("TextClick03.wav"u8);
                var kind = FilterE0!.GetText(FilterE0.SelectedE0);
                fixed (byte* text = kind)
                {
                    _kindEC.Assign(text, (uint)kind.Length - 1);
                    if (_kindEC.Length == 0) return true;
                    if (Client40?.OptionsManager is { } options && options.FindString(FilterOption) is var option && option != null) option->Value.Assign(text, (uint)kind.Length - 1);
                }
                SetKind(_kindEC.Span);
                ShowSlotsB0();
                return true;
            default:
                return base.OnAction(id);
        }
    }

    /// <summary>ChangeVaultSortSettings 00657DA0(the other way round) (RET 4; decompile): as in the hold.</summary>
    private void SortItems(bool reverse)
    {
        if (IsOnlyLookedAt || Client40?.OptionsManager is not { } options || Client40.GetSClient()?.OwnLocks?.RefusesToSort(InventoryC0) == true) return;
        if (reverse) ReverseE8 = !ReverseE8;
        else SortE4 = (SortE4 + 1) % 3;
        EnbCargoWindow.SendSort(Client40, options, 3, SortE4, ReverseE8, ReverseE8 ? "Reverse Sorting Vault by %s\0"u8 : "Sorting Vault by %s\0"u8);
        if (reverse)
        {
            var option = options.FindBoolean(ReverseOption);
            if (option != null) option->Value = (byte)(ReverseE8 ? 1 : 0);
        }
        else
        {
            var option = options.FindInteger(SortOption);
            if (option != null) option->Value = SortE4;
        }
    }
}
