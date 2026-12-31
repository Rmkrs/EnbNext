using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>What a vendor has: five wares in lines, up to six kinds of them to choose from, sorted by name or price; buy and sell, one or all (0x18C bytes, vtable 00AF8F70, model ce02a; ui_trade.cpp, 00650560..006538E0; "raw" stands
/// where it was read). The hold of the player's windows stands beside it, and a press there chooses what is to be sold. Dead in client.exe: 00651EC0, 006522D0, 00652BA0, 00652E70. Type: +0x18C.</summary>
public sealed unsafe class EnbVendorWindow : EnbInventoryWindow
{
    /// <summary>00B8BF74: ui_trade.cpp.</summary>
    private const uint File = 0x00B8BF74;
    private const uint NoModel = 0x00B7A284, NoButton = 0x00B832D0, NoRender = 0x00B8C038, NoTradeRender = 0x00B8C028, NoObject = 0x00B7200C, NoFont = 0x00B76DB0;

    private const int Wares = 5, Kinds = 6, Buttons = 13;
    /// <summary>The places of the buttons behind the kinds; their ids are 6 more.</summary>
    private const int BuyOne = 6, BuyPile = 7, SellOne = 8, SellAll = 9, Compare = 10, SortWay = 11, Exit = 12;
    /// <summary><see cref="Kind13C"/>: no kind; what goes with what the player has.</summary>
    public const int NoKind = -2, Comparing = -3;
    /// <summary><see cref="Asks174"/>.</summary>
    private const int AsksBuy = 1, AsksSellOne = 2, AsksSellAll = 3, AsksSellStack = 4;

    private static ReadOnlySpan<byte> LayoutFile => "fa_ce02a.ini\0"u8;
    private static ReadOnlySpan<byte> QuestionName => "BUY_CONFIRMATION\0"u8;
    private static ReadOnlySpan<byte> ByNameOption => "Trade_Sort_By_Name"u8;
    private static readonly byte* s_money = EnbInternedText.Intern("Money"u8);

    /// <summary>00B8BE98: the parts of the buttons.</summary>
    private static readonly string[] s_parts = ["category00", "category01", "category02", "category03", "category04", "category05", "buy", "buy_stack", "sell", "sellall", "compare", "sort", "exit"];
    /// <summary>00BAE854: the kinds of wares, by the number of their bit.</summary>
    private static readonly byte[][] s_kinds = [.. "Devices,Weapon,Shields,Sensors,Ejection,Turrets,Engines,Reactors,Controller,Robots,Ammo,Equipable,Activatable,Goods,Beam,Missile,Projectile,Counter,Override"
        .Split(',').Select(s => System.Text.Encoding.ASCII.GetBytes(s + "\0"))];

    /// <summary>+0xD0: its model, counted.</summary>
    public EnbRenderObjClass? ModelD0 { get; private set; }
    /// <summary>+0xD4: the buttons.</summary>
    private readonly EnbUiButtonGadget?[] _buttonsD4 = new EnbUiButtonGadget?[Buttons];
    /// <summary>+0x108: the bar behind each ware, which stands for its slot.</summary>
    private readonly EnbProxyGadget?[] _bars108 = new EnbProxyGadget?[Wares];
    /// <summary>+0x11C: the kinds the vendor has, a bit each; +0x120: the numbers of the first six; +0x138: how many.</summary>
    private uint _types11C;
    private readonly int[] _kinds120 = new int[Kinds];
    public int KindCount138 { get; private set; }
    /// <summary>+0x13C: the place of the kind that is shown.</summary>
    public int Kind13C { get; private set; } = NoKind;
    /// <summary>+0x140: the slot of the hold that was chosen in the last frame.</summary>
    private int _held140 = -1;
    /// <summary>+0x148: the money that is written.</summary>
    private long _money148;
    /// <summary>+0x150 (its entries +0x154..+0x15C): the hold, the equipment and the vault, counted; there from the first comparison on.</summary>
    private readonly EnbStdVector<EnbInventoryData?> _owned150 = new();
    /// <summary>+0x160: the scroll bar.</summary>
    public EnbInventorySliderGadget? Slider160 { get; private set; }
    /// <summary>+0x164: the player's windows, counted in retail.</summary>
    private IEnbPlayerWindows? _windows164;
    /// <summary>+0x168, +0x16C: the picture of a bar, and of the one that is chosen; counted.</summary>
    private EnbTextureClass? _plain168, _chosen16C;
    /// <summary>+0x170: the place of the chosen ware in the window; -1 none.</summary>
    public int Place170 { get; private set; } = -1;
    /// <summary>+0x174: what the question is about; 0 nothing.</summary>
    public int Asks174 { get; private set; }
    /// <summary>+0x178: in so many frames the wares are looked at anew without a change.</summary>
    private int _anew178;
    /// <summary>+0x17C (its entries +0x180..+0x188): the slots in the order they are shown.</summary>
    private EnbHeapVector<int> _order17C;

    // ---- for Next's own window over it: no field of retail's ----

    internal const int FirstKindId = 6, BuyId = BuyOne + 6, BuyPileId = BuyPile + 6, SellId = SellOne + 6, SellAllId = SellAll + 6, CompareId = Compare + 6, SortId = SortWay + 6, ExitId = Exit + 6;
    internal int KindAt(int place) => _kinds120[place];
    internal bool IsByName => SortsByName;
    internal bool CanPress(int id) => _buttonsD4[id - 6]?.IsEnabled() == true;
    internal EnbInventoryWindow? Hold => _windows164?.OpenHold;
    /// <summary>What is asked now; null nothing. The same object as long as it is the same question.</summary>
    internal string? AskedText
    {
        get => Asks174 == 0 ? null : field;
        private set;
    }

    private static ReadOnlySpan<byte> EnbItemsText(ReadOnlySpan<byte> text) => text.IndexOf((byte)0) is var end and >= 0 ? text[..end] : text;

    /// <summary>The view's window with the question.</summary>
    internal nuint QuestionKey => (View48?.Object34 as EnbInterfaceWindow)?.Key ?? 0;

    /// <summary>The answer, which is given in Next's own window.</summary>
    internal void AnswerQuestion(bool yes)
    {
        if (Asks174 == 0) return;
        if (yes && CanSell()) Accepted();
        else AskNoMore();
    }

    /// <summary>That ware is chosen. A question about a pile looks at the five places for its price, so it comes onto one of them.</summary>
    internal void ChooseWare(int slot)
    {
        int place = _order17C.Entries.IndexOf(slot);
        if (place < 0) return;
        if ((uint)(place - FirstA8) >= Wares && Slider160 is { } slider)
        {
            slider.CountSlots(false); // which it does itself only under the mouse
            slider.SetValue(Math.Clamp(place, 0, Math.Max(0, _order17C.Count - Wares)), true);
        }
        ChooseSlot(slot);
    }

    internal void ChooseNoWare() => ChooseNone();

    /// <summary>A button by its place.</summary>
    public EnbUiButtonGadget? GetButton(int place) => _buttonsD4[place];
    /// <summary>The bar behind a ware.</summary>
    public EnbProxyGadget? GetBar(int place) => _bars108[place];
    /// <summary>+0x17C.</summary>
    public ReadOnlySpan<int> Order => _order17C.Entries;

    /// <summary>00650560(sclient) (RET 4; decompile): without the player's windows asserted (00B8BF70, line 0x6A).</summary>
    public EnbVendorWindow(IEnbInterfaceClient? client) : base(client, EnbInventoryWindowKind.VendorTrade, 0x18C)
    {
        _order17C.Construct();
        EnbInterfaceLayoutMap.Instance!.Load(EnbClientGameObject.Files!, LayoutFile);
        _windows164 = client?.PlayerWindows1284;
        if (_windows164 is null) EnbRetailReport.ReportAssertionFailure(0x00B8BF70, File, 0x6A);
    }

    /// <summary>vt+0 00650790 -&gt; 006507C0 (decompile).</summary>
    protected override void Destruct()
    {
        RemoveSlotsBC();
        EnbAttachedTexts.Instance?.Remove(ModelD0);
        EnbInterfaceLayoutMap.Instance?.Release(EnbClientGameObject.Files!, LayoutFile);
        if (Slider160 is not null)
        {
            Slider160.Detach();
            EnbGadget.Destroy(Slider160);
            Slider160 = null;
        }
        // 005A7DE0: the lines over the picture, all at their end.
        Client40?.GetSClient()?.EndLines1280();
        _order17C.Destruct();
        _chosen16C?.ReleaseRef();
        _plain168?.ReleaseRef();
        _chosen16C = _plain168 = null;
        _windows164 = null;
        for (int i = 0; i < _owned150.Count; i++) _owned150[i]?.ReleaseRef();
        _owned150.Erase(0, _owned150.Count);
        ModelD0?.ReleaseRef();
        ModelD0 = null;
        base.Destruct();
    }

    /// <summary>vt+0x54 00650A40 (raw): the model ce02a with its texts, five slots with a bar behind each, the buttons with their texts, the background, the scroll bar for five notches of one slot, and the keys Alt+S (sell) and Alt+B (buy). No model:
    /// reported (line 0x89), and nothing more; without the slots nothing more either.</summary>
    public override void Load()
    {
        base.Load();
        ModelD0 = EnbW3DAssetManager.Instance!.CreateRenderObj("ce02a");
        if (ModelD0 is not { } model)
        {
            EnbRetailReport.ReportFailIfTriggered(NoModel, File, 0x89);
            return;
        }
        EnbAttachedTexts.Instance!.Add(model);
        Objects58.Add(model, null);
        if (!AddSlots(model, "ce02a.W%02d", Wares) || GetGadget(0) is not { } first)
        {
            model.ReleaseRef();
            ModelD0 = null;
            return;
        }
        int sort = first.Sort0C;
        for (int i = 0; i < Wares; i++) AddBar(model, i);
        _plain168 = _bars108[0]?.GetTexture();
        _plain168?.AddRef();
        if (_plain168 is null) EnbRetailReport.ReportAssertionFailure(0x00B7F0E8, File, 0xBE);
        _chosen16C = EnbW3DAssetManager.Instance.GetTexture("I_blank_SEL.tga", 1, 0, true);
        if (_chosen16C is null) EnbRetailReport.ReportAssertionFailure(0x00B7F0BC, File, 0xC2);
        for (int i = 0; i < Buttons; i++)
        {
            var part = model.GetSubObjectByName(s_parts[i]);
            if (part is null)
            {
                EnbRetailReport.ReportFailIfTriggered(NoObject, File, 0xC7);
                continue;
            }
            EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(part, false);
            var button = new EnbUiButtonGadget(part, 0x55, EnbButtonGadget.HidesOff);
            _buttonsD4[i] = button;
            button.SetSort(sort);
            part.ReleaseRef();
            Gadgets64.Add(button, i + 6, View48);
            if (i != Exit) button.SetTextElement(EnbAttachedTexts.Instance.Get(System.Text.Encoding.ASCII.GetBytes(s_parts[i] + "_ce02a\0"), model));
        }
        Gadgets64.Add(new EnbWindowBackGadget(model), 5, View48);
        Slider160 = new EnbInventorySliderGadget(this);
        Slider160.Attach(model, false, 0);
        Slider160.SetSlots(5, 1);
        Slider160.SetSort(sort);
        Gadgets64.Add(Slider160, 0x19, View48, true, true);
        AddKey(0x53, SellOne + 6);
        AddKey(0x42, BuyOne + 6);
        _buttonsD4[Compare]?.SetLocalizedTooltip("UI_TRADE\0"u8, "COMPARE\0"u8);
        var tutorial = model.GetSubObjectByName("tutorial");
        tutorial?.SetHidden(true);
        ShowSortWay();
        tutorial?.ReleaseRef();
    }

    // In line in 00650A40: the bar "HIGHLIGHT00" and on, one level behind its slot; the texts of the ware beside it.
    private void AddBar(EnbRenderObjClass model, int place)
    {
        if (GetGadget(place) is not { } gadget)
        {
            EnbRetailReport.ReportFailIfTriggered(NoButton, File, 0x9E);
            return;
        }
        if (gadget.Render64 is not { } render)
        {
            EnbRetailReport.ReportFailIfTriggered(NoRender, File, 0xA1);
            return;
        }
        if (render is not EnbInventoryTradeRender trade)
        {
            EnbRetailReport.ReportFailIfTriggered(NoTradeRender, File, 0xA4);
            return;
        }
        trade.SetTexts(model, place, "ce02a\0"u8);
        var part = model.GetSubObjectByName($"HIGHLIGHT{place:00}");
        if (part is null)
        {
            EnbRetailReport.ReportFailIfTriggered(NoObject, File, 0xAB);
            return;
        }
        EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(part, false);
        var layer = new EnbRenderLayer();
        var bar = new EnbProxyGadget(part, in layer, 0x55);
        _bars108[place] = bar;
        part.ReleaseRef();
        bar.SetTarget(gadget);
        bar.SetSortFrom(-1, gadget);
        Gadgets64.Add(bar, place + 0x14, View48);
    }

    private void AddKey(ushort key, int id)
    {
        var e = new EnbInputEvent { Key = key, Flags = 0x400 };
        Keys4C.Add(in e, id);
    }

    /// <summary>vt+0x58 00651390 (decompile), on its own layer: the hold beside it, whose slots can be chosen; the first kind of wares. Without the player's windows reported (00B8C060, line 0xF7).</summary>
    public override void Open()
    {
        var sort = new EnbLocalInterfaceSort(this);
        try
        {
            if (_windows164 is null)
            {
                EnbRetailReport.ReportFailIfTriggered(0x00B8C060, File, 0xF7);
                return;
            }
            _windows164.ChooseInHold(true);
            base.Open();
            ShowMoney(true);
            ShowKind(0);
            _anew178 = 3;
            _held140 = -1;
        }
        finally { sort.Close(); }
    }

    /// <summary>vt+0x5C 00651470 (decompile): the question away, and the hold closed.</summary>
    public override void Close()
    {
        Kind13C = NoKind;
        AskNoMore();
        _windows164?.ChooseInHold(false);
        _order17C.Clear();
        base.Close();
    }

    // In line everywhere: the question about this window away.
    private void AskNoMore()
    {
        (View48?.Object34 as IEnbViewQuestion)?.Cancel(QuestionName);
        Asks174 = 0;
    }

    /// <summary>vt+0x60 RefreshVendorInventoryUiMaybe 00651510 (raw): the money, the answer to the question, what is chosen in the hold and can be sold; the wares looked at anew three frames long and when the hold is new; what is chosen here
    /// and can be bought. None of the player's windows is open any more: it closes.</summary>
    public override void Step()
    {
        ShowMoney(false);
        StepQuestion();
        bool one = false, all = false;
        var hold = _windows164?.Hold;
        if (hold is not null)
        {
            if (_held140 != hold.SelectedB4)
            {
                AskNoMore();
                _held140 = hold.SelectedB4;
            }
            if (hold.SelectedB4 != -1)
            {
                int count = hold.Items.Items54.GetStackCount(hold.SelectedB4);
                if (count > 0) one = true;
                else hold.Unchoose();
                all = count > 1;
            }
        }
        if (_anew178 > 0 || hold is not null && hold.Items.IsNew18())
        {
            float notch = Slider160?.Value_D4 ?? 0f;
            if (Kind13C == Comparing) ShowComparison();
            // No kind at all: retail reads a gadget's address in front of the numbers and shows by its low bits. There is nothing to show then.
            else Items.SetFilter(Kind13C == NoKind ? 0 : BitOf(_kinds120[Kind13C]), null);
            Slider160?.SetValue(notch, false);
            _anew178--;
        }
        _buttonsD4[SellOne]?.SetEnabled(one);
        _buttonsD4[SellAll]?.SetEnabled(all);
        one = all = false;
        if (SelectedB4 >= 0 && Items.Items54.FindItem(SelectedB4, false) is { } item)
        {
            one = true;
            all = item.MaxStack50 > 1;
        }
        if (_buttonsD4[BuyOne] is { } buy && buy.IsEnabled() != one) buy.SetEnabled(one);
        if (_buttonsD4[BuyPile] is { } pile && pile.IsEnabled() != all) pile.SetEnabled(all);
        if (_windows164?.IsAnyOpen != true) Close();
        base.Step();
    }

    private static uint BitOf(int kind) => kind == -1 ? 0u : 1u << kind;

    /// <summary>vt+0x68 00651830(id) (RET 4; decompile): a kind (6 to 11), a button, or a key; each with its sound. What the button of a key cannot do now, the key cannot either.</summary>
    public override bool OnAction(int id)
    {
        switch (id - 6)
        {
            case >= 0 and < Kinds:
                AskNoMore();
                ShowKind(id - 6);
                EnbBridgeInterfaceMesh.PlaySound("fontclick.wav"u8);
                return true;
            case BuyOne:
                if (Uses(BuyOne)) Buy(false);
                return true;
            case BuyPile:
                if (Uses(BuyPile)) AskBuy();
                return true;
            case SellOne:
                if (Uses(SellOne)) Sell164(false);
                return true;
            case SellAll:
                if (Uses(SellAll)) AskSell();
                return true;
            case Compare:
                EnbBridgeInterfaceMesh.PlaySound("fontclick.wav"u8);
                ShowComparison();
                AskNoMore();
                return true;
            case SortWay:
                EnbBridgeInterfaceMesh.PlaySound("fontclick.wav"u8);
                if (Client40?.OptionsManager is { } options && options.FindBoolean(ByNameOption) is var option && option != null) option->Value = (byte)(option->Value == 0 ? 1 : 0);
                ShowSortWay();
                if (Kind13C == Comparing)
                {
                    ChooseNone();
                    ShowComparison();
                }
                else ShowKind(Kind13C);
                AskNoMore();
                return true;
            case Exit:
                EnbBridgeInterfaceMesh.PlaySound("Roll_Select02b.wav"u8);
                AskNoMore();
                Close();
                return true;
            case >= 0x14 - 6 and < 0x19 - 6:
                EnbRetailReport.ReportAssertionFailure(0x00B6F5E0, File, 0x1D2);
                return true;
            default:
                return base.OnAction(id);
        }
    }

    private bool Uses(int button)
    {
        if (_buttonsD4[button]?.IsEnabled() != true) return false;
        EnbBridgeInterfaceMesh.PlaySound("Roll_Select02b.wav"u8);
        AskNoMore();
        return true;
    }

    private bool SortsByName => Client40?.OptionsManager?.GetBoolean(ByNameOption) ?? false;

    /// <summary>00653A80 (decompile; in line in 00650A40): the button says the other way.</summary>
    private void ShowSortWay()
    {
        if (_buttonsD4[SortWay] is not { } button) return;
        bool byName = SortsByName;
        button.Text34?.SetTextWidgetText(byName ? "Price sort\0"u8 : "Name sort\0"u8, 0);
        button.SetLocalizedTooltip("UI_TRADE\0"u8, byName ? "SORT_PRICE\0"u8 : "SORT_NAME\0"u8);
    }

    /// <summary>In line in 00651C30 and 00651D10: which kinds the vendor has, the first six of them; true when they are others than before.</summary>
    private bool ReadKinds()
    {
        uint types = Items.Types160;
        if (types == _types11C) return false;
        _types11C = types;
        Array.Clear(_kinds120);
        KindCount138 = 0;
        for (int i = 0; i < 0x13 && KindCount138 < Kinds; i++) if ((types >> i & 1) != 0) _kinds120[KindCount138++] = i;
        ShowKinds();
        return true;
    }

    /// <summary>vt+0xCC 00651C30 (decompile): other slots; with other kinds the one at the same place is shown, or the first.</summary>
    protected override void OnSlotsChangedCC()
    {
        if (ReadKinds() && KindCount138 > 0) ShowKind(Kind13C == NoKind ? 0 : Kind13C);
        base.OnSlotsChangedCC();
    }

    /// <summary>vt+0xD0 00651D10 (decompile): the kinds, then the base's vt+0xCC, not its vt+0xD0: shown from the first slot again.</summary>
    protected override void OnContentsChangedD0()
    {
        ReadKinds();
        base.OnSlotsChangedCC();
    }

    /// <summary>vt+0xC8 00651DB0 (raw): the bar of the chosen ware. As in retail the place it had is compared with the slot that is chosen, so while those are two numbers a question goes away at once with every other look at the slots. A slot that is
    /// not shown in any order counts as the first one.</summary>
    protected override void ShowSelectedC8()
    {
        if ((uint)Place170 < Wares) _bars108[Place170]?.SetTexture(_plain168);
        bool other = Place170 != SelectedB4;
        Place170 = SelectedB4;
        if (SelectedB4 != -1)
        {
            int place = _order17C.Entries.IndexOf(SelectedB4);
            Place170 = (place < 0 ? 0 : place) - FirstA8;
        }
        if ((uint)Place170 >= Wares) return;
        _bars108[Place170]?.SetTexture(_chosen16C);
        if (other) AskNoMore();
    }

    private void ChooseNone()
    {
        SelectedB4 = -1;
        ShowSelectedC8();
        Place170 = -1;
    }

    /// <summary>00651F60(place) (RET 4; decompile): the wares of that kind, the last one for a place behind it; none is chosen.</summary>
    private void ShowKind(int place)
    {
        if (KindCount138 > 0 && place != NoKind)
        {
            Kind13C = Math.Max(Math.Min(place, KindCount138 - 1), 0);
            Items.SetFilter(BitOf(_kinds120[Kind13C]), null);
        }
        else
        {
            if (KindCount138 > 0) Items.SetFilter(0, null);
            Kind13C = NoKind;
        }
        ShowKinds();
        ChooseNone();
        SortWares();
    }

    /// <summary>ApplyAllPlayerInventorySources 00652030 (decompile): the wares of which the player has one, in the hold, on the ship, as ammunition or in the vault.</summary>
    private void ShowComparison()
    {
        if (Kind13C != Comparing) ChooseNone();
        Kind13C = Comparing;
        ShowKinds();
        FindOwned();
        EnbHeapHashSet kinds = default;
        kinds.Construct(100);
        for (int i = 0; i < _owned150.Count; i++)
        {
            var data = _owned150[i]!;
            data.Refresh();
            int count = data.GetSlotCount();
            for (int slot = 0; slot < count; slot++)
            {
                int key = data.GetKey(slot);
                if (data.Items54.GetItemId(key) is var item and not (-1 or -2)) kinds.Insert((uint)item);
                if (data.AmmoD8.GetItemId(key) is var ammo and not (-1 or -2)) kinds.Insert((uint)ammo);
            }
        }
        Items.SetFilter(uint.MaxValue, &kinds);
        SortWares();
        kinds.Destruct();
    }

    /// <summary>EnsurePlayerInventoryBindings 00652670 (decompile): the three lists, once.</summary>
    private void FindOwned()
    {
        if (_owned150.Count != 0) return;
        var sclient = Client40!.GetSClient();
        _owned150.PushBack(new EnbInventoryData(EnbInventoryKind.Cargo, sclient));
        _owned150.PushBack(new EnbInventoryData(EnbInventoryKind.Equipped, sclient));
        _owned150.PushBack(new EnbInventoryData(EnbInventoryKind.Vault, sclient));
    }

    /// <summary>00652360 (raw): the buttons of the kinds: their names, the chosen one in the other colour (all while there is none); a place without a kind is off. A button that is not there is reported (line 0x2A2), one without a text too (0x2A8).
    /// </summary>
    private void ShowKinds()
    {
        for (int i = 0; i < Kinds; i++)
        {
            if (_buttonsD4[i] is not { } button)
            {
                EnbRetailReport.ReportFailIfTriggered(NoButton, File, 0x2A2);
                continue;
            }
            button.SetEnabled(i == Kind13C || i < KindCount138);
            if (button.Text34 is not { } text)
            {
                EnbRetailReport.ReportFailIfTriggered(NoFont, File, 0x2A8);
                continue;
            }
            text.SetTextWidgetText(s_kinds[_kinds120[i]], 0);
            text.SetActiveColour(Kind13C == NoKind || i == Kind13C);
        }
    }

    /// <summary>00652450(anew) (RET 4; decompile): the player's money, with commas, when it is another or for a window that opens. Without a valid number nothing is written.</summary>
    private void ShowMoney(bool anew)
    {
        EnbAuxDataName name = default;
        name.Construct(s_money);
        var money = EnbAuxDataTrees.FindUInt64(Client40!.GetSClient()!.PlayerTree12C0, &name);
        if (money == null || money->Property.State == 0)
        {
            _money148 = uint.MaxValue;
            return;
        }
        if (_money148 == (long)money->Value && !anew) return;
        _money148 = (long)money->Value;
        Span<byte> text = stackalloc byte[EnbNumberText.Size];
        EnbNumberText.Write(_money148, true, text);
        EnbAttachedTexts.Instance!.Get("credits00_ce02a\0"u8, ModelD0).SetTextWidgetText(text, 0);
    }

    private void Ask(int about, ReadOnlySpan<byte> text)
    {
        (View48?.Object34 as IEnbViewQuestion)?.Ask(QuestionName, text, 0x140);
        Asks174 = about;
        AskedText = System.Text.Encoding.Latin1.GetString(EnbItemsText(text));
    }

    /// <summary>00652890 (raw): "Confirm purchase of 10 Rounds for 1,200 credits?" The price is that of the slot on the chosen bar. Reported: no slot (line 0x2D9), nothing that draws it (0x2DC), or not a ware (0x2DF).</summary>
    private void AskBuy()
    {
        if ((uint)Place170 >= Wares) return;
        if (GetGadget(Place170) is not { } gadget)
        {
            EnbRetailReport.ReportFailIfTriggered(NoButton, File, 0x2D9);
            return;
        }
        if (gadget.Render64 is not { } render)
        {
            EnbRetailReport.ReportFailIfTriggered(NoRender, File, 0x2DC);
            return;
        }
        if (render is not EnbInventoryTradeRender trade)
        {
            EnbRetailReport.ReportFailIfTriggered(NoTradeRender, File, 0x2DF);
            return;
        }
        ulong price = Items.Items54.GetPrice(trade.Slot20);
        int pile = 0;
        EnbHeapString ware = default;
        ware.Construct();
        GetChosenWare(ref pile, ref ware);
        Span<byte> cost = stackalloc byte[EnbNumberText.Size], text = stackalloc byte[0x80];
        EnbNumberText.Write(EnbRetailVendorCurrency.PurchaseTotal(price, (uint)pile), true, cost);
        text.Clear();
        var line = new EnbCrtSnprintf(text, "Confirm purchase of %d %s for %s credits?\0"u8);
        line.Int(pile);
        line.Str(EnbItemExaminationWindow.TextOf(ref ware));
        line.Str(cost);
        line.End();
        text[^1] = 0;
        ware.Destruct();
        Ask(AsksBuy, text);
    }

    /// <summary>00652C60 (raw): "Are you sure you want to sell the whole stack for 1,200 credits?"; 0 without a hold that is open.</summary>
    private void AskSell()
    {
        long total = 0;
        if (_windows164?.OpenHold is { } hold)
        {
            ref var items = ref hold.Items.Items54;
            total = EnbRetailVendorCurrency.SaleTotal(items.GetPrice(hold.SelectedB4), (uint)items.GetStackCount(hold.SelectedB4));
        }
        Span<byte> cost = stackalloc byte[EnbNumberText.Size], text = stackalloc byte[0x80];
        EnbNumberText.Write(total, true, cost);
        text.Clear();
        var line = new EnbCrtSnprintf(text, "Are you sure you want to sell the whole stack for %s credits?\0"u8);
        line.Str(cost);
        line.End();
        text[^1] = 0;
        Ask(AsksSellStack, text);
    }

    /// <summary>00652EB0 (decompile): what is to be sold is still there; for the question about a purchase always.</summary>
    private bool CanSell()
    {
        if (Asks174 == AsksBuy) return true;
        if (_windows164?.OpenHold is not { } hold || hold.SelectedB4 == -1) return false;
        return hold.Items.Items54.FindItem(hold.SelectedB4, false) is not null;
    }

    /// <summary>00652FF0 (decompile), once a frame: the answer. The yes to a whole stack can bring the next question, about the loss.</summary>
    private void StepQuestion()
    {
        if (View48?.Object34 is not IEnbViewQuestion { Open7C: true } question) return;
        if (CanSell())
        {
            int answer = question.TakeAnswer(QuestionName);
            if (answer == 0) return;
            if (answer == 1)
            {
                Accepted();
                return;
            }
        }
        AskNoMore();
    }

    // In line in 00652FF0.
    private void Accepted()
    {
        switch (Asks174)
        {
            case AsksBuy: Buy(true); break;
            case AsksSellOne: _windows164!.OpenHold?.Sell(false); break;
            case AsksSellAll: _windows164!.OpenHold?.Sell(true); break;
            case AsksSellStack:
                AskNoMore();
                Sell164(true);
                return;
        }
        AskNoMore();
    }

    /// <summary>006531F0(all) (RET 4; raw): sold, but goods (kind 0xD) the player paid more for are asked about first: less than half of it is a significant loss.</summary>
    private void Sell164(bool all)
    {
        if (!CanSell() || _windows164!.OpenHold is not { } hold) return;
        ref var items = ref hold.Items.Items54;
        int slot = hold.SelectedB4;
        long price = (long)items.GetPrice(slot);
        float paid = items.GetAverageCost(slot);
        if (items.FindItem(slot, false)!.ItemType0C == 0xD && price < EnbX87.Ftol(paid))
        {
            Ask(all ? AsksSellAll : AsksSellOne, price < EnbX87.Ftol(paid * 0.5f)
                ? "You will take significant losses on this sale. Do you wish to proceed?\0"u8 : "You will take a loss on this sale. Do you wish to proceed?\0"u8);
            return;
        }
        hold.Sell(all);
    }

    /// <summary>00653450 (decompile): the slots in order, by their name or by their price; of two equal ones the first stays first. Reported: no slot in the window (line 0x38F), nothing that draws it (0x392), or not a ware (0x395).</summary>
    private void SortWares()
    {
        if (GadgetCount == 0 || GetGadget(0) is not { } gadget)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B8C1D4, File, 0x38F);
            return;
        }
        if (gadget.Render64 is not { } render)
        {
            EnbRetailReport.ReportFailIfTriggered(NoRender, File, 0x392);
            return;
        }
        if (render is not EnbInventoryTradeRender)
        {
            EnbRetailReport.ReportFailIfTriggered(NoTradeRender, File, 0x395);
            return;
        }
        ref var items = ref Items.Items54;
        _order17C.Clear();
        bool byName = SortsByName;
        int count = Data98!.GetSlotCount();
        for (int i = 0; i < count; i++)
        {
            int slot = Data98.GetKey(i);
            long price = byName ? 0 : (long)items.GetPrice(slot);
            var name = byName ? NameOf(ref items, slot) : default;
            int at = 0;
            for (; at < _order17C.Count; at++)
            {
                int there = _order17C[at];
                if (byName ? name.SequenceCompareTo(NameOf(ref items, there)) < 0 : price < (long)items.GetPrice(there)) break;
            }
            _order17C.Insert(at, &slot);
        }
        ShowSlotsB0();
    }

    private static ReadOnlySpan<byte> NameOf(ref EnbInventoryPeek items, int slot) => items.FindItem(slot, true) is { } item ? item.Name14.Span : default;

    /// <summary>vt+0xB0 006538E0 (raw): while it is open, the slots by their order.</summary>
    protected override void ShowSlotsB0()
    {
        if (!Open7C) return;
        if (FirstA8 == -1) FirstA8 = 0;
        for (int i = 0; i < GadgetCount; i++) SetSlotB4((uint)(i + FirstA8) < (uint)_order17C.Count ? _order17C[i + FirstA8] : -1, i);
        ShowSelectedC8();
    }
}
