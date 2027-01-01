using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>A small window with a line to type in, a number or a name (0xD0 bytes, vtable 00AF88BC, model TRADE01A; ui_stringentry.cpp, 00649890..0064A2E0; "raw" stands where it was read). Its maker asks <see cref="ResultC0"/>
/// each frame, and closes it. Type: base +0xAC, +0xD0.</summary>
public sealed unsafe class EnbTextEntryWindow : EnbMeshWindow
{
    /// <summary>What can be typed (+0xC4): a number, a name; else anything.</summary>
    public const int Number = 0, Name = 1;
    private const int Cancel = 1, Exit = 2, Confirm = 3, Value = 4;
    /// <summary>For Next's own window over it.</summary>
    internal const int CancelId = Cancel, ConfirmId = Confirm;

    private static ReadOnlySpan<byte> LayoutFile => "FA_TRADE01A.INI\0"u8;

    /// <summary>+0xAC: the line.</summary>
    public EnbTextGadget? LineAC { get; private set; }
    /// <summary>+0xB0: the buttons: cancel, close, confirm, and the line's own.</summary>
    private readonly EnbUiButtonGadget?[] _buttonsB0 = new EnbUiButtonGadget?[4];
    /// <summary>+0xC0: 0 the player types, 1 no, 2 yes.</summary>
    public int ResultC0 { get; private set; }
    /// <summary>+0xC4, +0xC8: what can be typed, and how much.</summary>
    private readonly int _kindC4, _lengthC8;
    /// <summary>+0xCC: the line had the keys; when it has them no more (Return), that is a yes.</summary>
    private bool _typesCC;
    /// <summary>+0xCD: written as a name (004BE9D0), each frame. The guild's windows set it.</summary>
    public bool AsNameCD;

    /// <summary>A button by its place.</summary>
    public EnbUiButtonGadget? GetButton(int place) => _buttonsB0[place];

    /// <summary>00649890(client, what, how much) (RET 0xC; raw).</summary>
    public EnbTextEntryWindow(IEnbInterfaceClient? client, int kind, int length) : base(new EnbBridgeInterfaceMesh("TRADE01A", 1), client, 0xD0)
    {
        (_kindC4, _lengthC8) = (kind, length);
        EnbInterfaceLayoutMap.Instance!.Load(EnbClientGameObject.Files!, LayoutFile);
        EnbAttachedTexts.Instance!.Add(Mesh84.Model1C);
    }

    /// <summary>vt+0 006499D0 -&gt; 00649A00 (decompile).</summary>
    protected override void Destruct()
    {
        EnbAttachedTexts.Instance?.Remove(Mesh84.Model1C);
        EnbInterfaceLayoutMap.Instance?.Release(EnbClientGameObject.Files!, LayoutFile);
        base.Destruct();
    }

    /// <summary>vt+0x54 00649AA0 (raw): the buttons, the line in the middle of the part of its style "VALUE_BUTTON01", the background it is moved by. Without its model nothing, where retail reads through a null.</summary>
    public override void Load()
    {
        if (Mesh84.Model1C is not { } model) return;
        for (int i = 0; i < _buttonsB0.Length; i++)
        {
            // 00B8BA54
            var part = model.GetSubObjectByName(i switch { 0 => "CANCEL", 1 => "EXIT", 2 => "CONFIRM", _ => "VALUE_BUTTON" });
            EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(part, false);
            var button = new EnbUiButtonGadget(part, 0x55, 3);
            _buttonsB0[i] = button;
            Gadgets64.Add(button, i + 1, View48);
            button.SetSort(-1001);
            button.SetLocalizedTooltip("UI_STRINGENTRY\0"u8, i switch { 0 => "CANCEL\0"u8, 1 => "EXIT\0"u8, 2 => "CONFIRM\0"u8, _ => "VALUE_BUTTON\0"u8 });
            part?.ReleaseRef();
        }
        // 00B08C98 is 4, 00B08CA8 0x40, 00B08C9C 8.
        uint flags = EnbTextGadget.Centred | (_kindC4 switch { Number => 0x44u, Name => 8u, _ => 0u });
        var box = model.GetSubObjectByName("TEXT_BOX");
        LineAC = new EnbTextGadget(this, _lengthC8, "VALUE_BUTTON01\0"u8, box, flags, null);
        SetText("\0"u8);
        Gadgets64.Add(LineAC, 6, View48);
        Gadgets64.Add(new EnbMovableBackGadget(model, default(System.Numerics.Vector3)), 7, View48);
        box?.ReleaseRef();
    }

    /// <summary>vt+0x58 00649E90 (decompile): opened with an empty line that has the keys.</summary>
    public override void Open()
    {
        if (Open7C || LineAC is null) return;
        var sort = new EnbLocalInterfaceSort(this);
        try
        {
            ResultC0 = 0;
            foreach (var button in _buttonsB0) button!.SetEnabled(true);
            OpenMesh();
            LineAC.SetActive(true);
            SetText("\0"u8);
            _typesCC = true;
        }
        finally { sort.Close(); }
    }

    /// <summary>vt+0x5C 00649F70 (decompile).</summary>
    public override void Close()
    {
        if (!Open7C) return;
        LineAC?.SetActive(false);
        foreach (var button in _buttonsB0) button?.SetEnabled(false);
        CloseMesh();
    }

    /// <summary>vt+0x60 00649FE0 (decompile): the line anew each frame; without the keys it is done.</summary>
    public override void Step()
    {
        if (LineAC is not { } line) return;
        if (AsNameCD)
        {
            byte* typed = line.CopyText();
            Span<byte> name = stackalloc byte[17];
            EnbShardInterface.Normalize(EnbGadget.TextOf(typed), name);
            EnbRetailHeap.FreeMemory(typed);
            SetText(name);
        }
        line.Changed38 = true;
        line.Update();
        if (_typesCC && !line.Active3C && ResultC0 == 0) ResultC0 = 2;
        base.Step();
    }

    /// <summary>vt+0x68 0064A110(id) (RET 4; decompile): each with its sound.</summary>
    public override bool OnAction(int id)
    {
        switch (id)
        {
            case Cancel or Exit:
                EnbBridgeInterfaceMesh.PlaySound("Roll_Select02b.wav"u8);
                LineAC!.SetActive(false);
                ResultC0 = 1;
                return true;
            case Confirm:
                EnbBridgeInterfaceMesh.PlaySound("Roll_Select02b.wav"u8);
                LineAC!.SetActive(false);
                ResultC0 = 2;
                return true;
            case Value:
                EnbBridgeInterfaceMesh.PlaySound("message_1.wav"u8);
                LineAC!.SetActive(true);
                SetText("\0"u8);
                _typesCC = true;
                return true;
            default:
                return false;
        }
    }

    /// <summary>0064A240: a copy of what was typed on the retail heap, which the caller frees; null before <see cref="Load"/>.</summary>
    public byte* CopyText() => LineAC is { } line ? line.CopyText() : null;

    /// <summary>0064A2B0(text) (RET 4): what stands in the line. A C text.</summary>
    public void SetText(ReadOnlySpan<byte> text)
    {
        fixed (byte* p = text) LineAC?.SetText(p, false);
    }

    /// <summary>0064A270(text) (RET 4): what it asks for, in "TITLE01".</summary>
    public void SetTitle(ReadOnlySpan<byte> text) => EnbAttachedTexts.Instance!.Get("TITLE01\0"u8, Mesh84.Model1C).SetTextWidgetText(text, 0);
}

/// <summary>The background of the trade between players (0x64 bytes, vtable 00AF6578, constructor 005E3F40(object, window) (RET 8; raw)): it takes nothing while that window is open. Type: +0x64.</summary>
public sealed class EnbTradeBackGadget : EnbWindowBackGadget
{
    /// <summary>+0x60: the window, counted.</summary>
    private EnbInterfaceWindow? _window60;

    public EnbTradeBackGadget(EnbRenderObjClass? robj, EnbInterfaceWindow window) : base(robj)
    {
        window.Count3C++;
        _window60 = window;
    }

    /// <summary>vt+0 005E4040 (decompile): the window let go.</summary>
    protected override void Destruct()
    {
        _window60?.Release();
        _window60 = null;
        base.Destruct();
    }

    /// <summary>vt+0x34 005E3EF0(event, x, y, events) (RET 0x10; decompile): the base's first, whose answer is then no.</summary>
    public override bool HandleInput(ref EnbInputEvent e, float x, float y, uint events) => base.HandleInput(ref e, x, y, events) && !_window60!.Open7C;
}

/// <summary>The trade between two players: six slots of each, their money, both persons, and who has said yes (0xE8 bytes, vtable 00AF64CC, model TRADE00A; ui_ptrade.cpp, 005E1BE0..005E3A00; "raw" stands where it was read). The
/// server moves everything; what each of them lays down is in the data of the two ships. (005E3210, which writes one of the money texts, is called by nothing.) Type: base +0xAC, +0xE8.</summary>
public sealed unsafe class EnbPlayerTradeWindow : EnbMeshWindow
{
    /// <summary>00B8513C: ui_ptrade.cpp.</summary>
    private const uint File = 0x00B8513C;
    private const int Cancel = 0, CancelToo = 1, Confirm = 2, Money = 3;
    /// <summary>What the packet 0x2C says: yes; no; no yes any more, for something changed; so much money.</summary>
    private const int SayYes = 0x15, SayNo = 0x16, SayChanged = 0x17, SayMoney = 0x18;

    private static ReadOnlySpan<byte> LayoutFile => "fa_trade00a.ini\0"u8;
    private static ReadOnlySpan<byte> ToldText => "REC_CONFIRM_TRADE00\0"u8;
    private static readonly byte* s_money = EnbInternedText.Intern("Money"u8);
    private static readonly byte* s_tradeMoney = EnbInternedText.Intern("TradeMoney"u8);
    private static readonly byte* s_playerTrade = EnbInternedText.Intern("Inventory.PlayerTrade"u8);

    /// <summary>+0xAC, +0xB0: what the player lays down, and the other one; counted.</summary>
    public EnbPartsInventoryWindow? MineAC { get; private set; }
    public EnbPartsInventoryWindow? TheirsB0 { get; private set; }
    /// <summary>+0xB4: how much money, asked; counted. (+0xB8 is set by nothing.)</summary>
    public EnbTextEntryWindow? AmountB4 { get; private set; }
    /// <summary>+0xBC: close, cancel, confirm, money.</summary>
    private readonly EnbUiButtonGadget?[] _buttonsBC = new EnbUiButtonGadget?[4];
    /// <summary>+0xCC, +0xD0: the two persons.</summary>
    public EnbAvatarPip? MeCC { get; private set; }
    public EnbAvatarPip? OtherD0 { get; private set; }
    /// <summary>+0xD4: 0 closed, 2 open. (No other value is written.)</summary>
    public int StateD4 { get; private set; }
    /// <summary>+0xD8: the seconds until it closes by itself, 0 not.</summary>
    public float ClosesD8 { get; private set; }
    /// <summary>+0xDC: it opened the hold, and closes it again.</summary>
    private bool _openedHoldDC;
    /// <summary>+0xDD: the player said yes; +0xDE: the other one did.</summary>
    public bool ConfirmedDD { get; private set; }
    public bool OtherConfirmedDE { get; private set; }
    /// <summary>+0xE0: the money the player lays down.</summary>
    public long OfferE0 { get; private set; }

    // ---- for Next's own window over it: no field of retail's ----

    internal const int CancelId = CancelToo + 1, ConfirmId = Confirm + 1, MoneyId = Money + 1;
    /// <summary>Counted up with each change of what it says.</summary>
    internal int Changes { get; private set; }
    /// <summary>What was said last: 1 the player has confirmed, 2 the other one has, 3 it is done; 0 nothing.</summary>
    internal int Told { get; private set; }
    /// <summary>The name of the other one, empty until it is known.</summary>
    internal string PartnerName { get; private set; } = "";
    /// <summary>Its buttons can be used and its slots are open.</summary>
    internal bool IsActive => StateD4 == 2 && MineAC is { Open7C: true };
    /// <summary>What the other one lays down; when it is done, what that was.</summary>
    internal long Received => Client40?.GetObject1134() is { } other && StateD4 == 2 ? field = GetMoney(other.AuxDataTree, s_tradeMoney) : field;

    // ---- for a click that moves an item into the first free box, or back into the first free slot of the hold: no field of retail's ----

    /// <summary>For how many seconds a place that something was sent to is kept when nothing comes to lie in it: the server has refused it, or does not answer.</summary>
    internal const float KeepsPlace = 2f;
    private readonly float[] _keptBoxes = new float[6], _keptSlots = new float[40];

    private EnbInventoryData? HoldItems => Client40?.GetSClient()?.PlayerWindows1284?.Hold?.Items;

    /// <summary>The first box of the player, or slot of the hold, in which nothing lies and that is not kept for something on its way; -1 none.</summary>
    internal int FindFree(bool ofHold)
    {
        if ((ofHold ? HoldItems : MineAC!.Items) is not { } items) return -1;
        var kept = ofHold ? _keptSlots : _keptBoxes;
        for (int i = 0; i < items.GetSlotCount(); i++)
            if (items.GetKey(i) is var place && (uint)place < (uint)kept.Length && kept[place] <= 0f && items.Items54.GetItemId(place) == -1) return place;
        return -1;
    }

    /// <summary>Something was sent to that place.</summary>
    internal void Keep(bool ofHold, int place) => (ofHold ? _keptSlots : _keptBoxes)[place] = KeepsPlace;

    private void StepKept()
    {
        var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
        float passed = EnbX87.MulU32(dx8.TextureClock - dx8.PreviousTextureClock, 0.001f);
        Step(_keptBoxes, MineAC!.Items, passed);
        Step(_keptSlots, HoldItems, passed);

        static void Step(float[] kept, EnbInventoryData? items, float passed)
        {
            for (int i = 0; i < kept.Length; i++) if (kept[i] > 0f) kept[i] = items is null || items.Items54.GetItemId(i) == -1 ? kept[i] - passed : 0f;
        }
    }

    /// <summary>A button by its place.</summary>
    public EnbUiButtonGadget? GetButton(int place) => _buttonsBC[place];

    /// <summary>ConstructPlayerTradeInterface 005E1BE0(client) (RET 4; decompile).</summary>
    public EnbPlayerTradeWindow(IEnbInterfaceClient? client) : base(new EnbBridgeInterfaceMesh("TRADE00A", 1), client, 0xE8)
    {
        EnbInterfaceLayoutMap.Instance!.Load(EnbClientGameObject.Files!, LayoutFile);
        EnbAttachedTexts.Instance!.Add(Mesh84.Model1C);
    }

    /// <summary>vt+0 005E1D80 (decompile): still open is asserted (00B79954, line 0x52).</summary>
    protected override void Destruct()
    {
        if (StateD4 != 0) EnbRetailReport.ReportAssertionFailure(0x00B79954, File, 0x52);
        MineAC?.Release();
        TheirsB0?.Release();
        AmountB4?.Release();
        MineAC = TheirsB0 = null;
        AmountB4 = null;
        MeCC?.Release();
        OtherD0?.Release();
        MeCC = OtherD0 = null;
        EnbAttachedTexts.Instance?.Remove(Mesh84.Model1C);
        EnbInterfaceLayoutMap.Instance?.Release(EnbClientGameObject.Files!, LayoutFile);
        base.Destruct();
    }

    /// <summary>vt+0x54 005E1FA0 (raw up to the tooltips): the buttons in the window's layer, all but the first with a text that is drawn one level before them; the slots of both on the parts "TRADE00A.C00" and "TRADE00A.X00" and on,
    /// in the layer of this window; the window that asks for the money; the background; the two persons. Without its model nothing, where retail reads through a null.</summary>
    public override void Load()
    {
        if (Mesh84.Model1C is not { } model) return;
        for (int i = 0; i < _buttonsBC.Length; i++)
        {
            // 00B850B0
            var part = model.GetSubObjectByName(i switch { 0 => "exit", 1 => "cancel", 2 => "confirm", _ => "money" });
            EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(part, false);
            var button = new EnbUiButtonGadget(part, in Layer88, 0x55, 3);
            _buttonsBC[i] = button;
            Gadgets64.Add(button, i + 1, View48);
            AddMeshGadget(button);
            if (i > 0 && part is not null)
            {
                // 00B850C0
                var text = EnbAttachedTexts.Instance!.Get(i switch { 1 => "CANCEL_TRADE00\0"u8, 2 => "CONFIRM_TRADE00\0"u8, _ => "MONEY_TRADE00\0"u8 }, model);
                text.SetStaticSortLevel(part.GetStaticSortLevel() - 1);
                button.SetTextElement(text);
            }
            part?.ReleaseRef();
        }
        _buttonsBC[CancelToo]!.SetLocalizedTooltip("UI_PTRADE\0"u8, "CANCEL\0"u8);
        _buttonsBC[Cancel]!.SetLocalizedTooltip("UI_PTRADE\0"u8, "CANCEL\0"u8);
        _buttonsBC[Confirm]!.SetLocalizedTooltip("UI_PTRADE\0"u8, "CONFIRM\0"u8);
        _buttonsBC[Money]!.SetLocalizedTooltip("UI_PTRADE\0"u8, "CREDITS\0"u8);
        var sclient = Client40?.GetSClient();
        MineAC = new EnbPartsInventoryWindow(sclient, model, 6, "TRADE00A.C%02d", EnbInventoryWindowKind.PlayerTrade);
        MineAC.JoinWindow(this);
        MineAC.Load();
        TheirsB0 = new EnbPartsInventoryWindow(sclient, model, 6, "TRADE00A.X%02d", EnbInventoryWindowKind.TargetTrade);
        TheirsB0.JoinWindow(this);
        TheirsB0.Load();
        AmountB4 = new EnbTextEntryWindow(sclient, EnbTextEntryWindow.Number, 9);
        AmountB4.Load();
        AmountB4.SetTitle("Enter Amount of Credits\0"u8);
        Gadgets64.Add(new EnbTradeBackGadget(model, AmountB4), 6, View48);
        if (MeCC is not null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B8517C, File, 0x91);
            return;
        }
        MeCC = new EnbAvatarPip();
        OtherD0 = new EnbAvatarPip();
    }

    /// <summary>vt+0x58 InitializePlayerTradeWindow 005E26F0 (decompile), on its own layer: the hold beside it, both persons, the money, the name of the player (none: asserted, line 0xBD), and that of the other one as soon as it is known.
    /// As in retail the money the player laid down the last time is still shown, for it is forgotten only after that.</summary>
    public override void Open()
    {
        if (StateD4 != 0 || Mesh84.Model1C is not { } model) return;
        var sort = new EnbLocalInterfaceSort(this);
        try
        {
            StateD4 = 2;
            Array.Clear(_keptBoxes);
            Array.Clear(_keptSlots);
            PartnerName = "";
            Changes++;
            var sclient = Client40!.GetSClient()!;
            _openedHoldDC = sclient.PlayerWindows1284?.Open(0) ?? false;
            Place(MeCC, sclient, model, "AVATAR_YOU");
            Place(OtherD0, sclient, model, "AVATAR_THEM");
            OpenMesh();
            ShowMoney();
            var texts = EnbAttachedTexts.Instance!;
            if (!WriteName("PLAYER_NAME_TRADE00\0"u8, sclient, Client40.PlayerId112C)) EnbRetailReport.ReportAssertionFailure(0x00B6E944, File, 0xBD);
            texts.Get("RECIPIENT_NAME_TRADE00\0"u8, model).SetTextWidgetText("\0"u8, 0);
            SetButtons(true);
            SetConfirmed(false);
            OfferE0 = 0;
            ClosesD8 = 0f;
        }
        finally { sort.Close(); }
    }

    private static void Place(EnbAvatarPip? picture, IEnbInterfaceClient sclient, EnbRenderObjClass model, string name)
    {
        var part = model.GetSubObjectByName(name);
        picture?.Init(sclient, part, false);
        part?.ReleaseRef();
    }

    // 0074C7B0 and 004C1200: the name of the avatar of that object; false: there is none yet.
    private bool WriteName(ReadOnlySpan<byte> text, IEnbInterfaceClient sclient, uint id)
    {
        EnbHeapString name = default;
        name.Construct();
        bool there = sclient.GetAvatarName(id, ref name);
        if (there) EnbAttachedTexts.Instance!.Get(text, Mesh84.Model1C).SetTextWidgetText(EnbItemExaminationWindow.TextOf(ref name), 0);
        if (there && id == Client40!.PartnerId1134)
        {
            PartnerName = System.Text.Encoding.Latin1.GetString(name.Span);
            Changes++;
        }
        name.Destruct();
        return there;
    }

    /// <summary>vt+0x5C 005E2B30 (decompile): closed with its windows, and the hold if it opened that.</summary>
    public override void Close()
    {
        if (StateD4 != 2) return;
        StateD4 = 0;
        MineAC!.Close();
        TheirsB0!.Close();
        AmountB4!.Close();
        if (_openedHoldDC) Client40!.GetSClient()!.PlayerWindows1284?.Close(0, true);
        SetConfirmed(false);
        SetOtherConfirmed(false);
        CloseMesh();
        MeCC?.Leave();
        OtherD0?.Leave();
    }

    /// <summary>vt+0x60 UpdatePlayerTradeWindow 005E2BF0 (raw).</summary>
    public override void Step()
    {
        if (Mesh84.Model1C is null) return;
        FindOtherName();
        StepAmount();
        StepData();
        MeCC?.Show(null, Client40!.PlayerId112C, null);
        OtherD0?.Show(null, Client40!.PartnerId1134, null);
        base.Step();
        StepKept();
        if (!(ClosesD8 > 0f)) return;
        var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
        ClosesD8 -= EnbX87.MulU32(dx8.TextureClock - dx8.PreviousTextureClock, 0.001f);
        if (!(ClosesD8 < 0f)) return;
        ClosesD8 = 0f;
        Close();
    }

    /// <summary>005E3C90 (decompile): the name of the other one, while there is none in the text.</summary>
    private void FindOtherName()
    {
        var name = EnbAttachedTexts.Instance!.Get("RECIPIENT_NAME_TRADE00\0"u8, Mesh84.Model1C).Text.Text;
        if (name is { Length: > 0 } && name[0] is not (0 or (byte)' ')) return;
        WriteName("RECIPIENT_NAME_TRADE00\0"u8, Client40!.GetSClient()!, Client40.PartnerId1134);
    }

    /// <summary>vt+0x68 HandleTradeDialogAction 005E2CE0(id) (RET 4; raw): the server is told no or yes, or the money is asked; each with its sound.</summary>
    public override bool OnAction(int id)
    {
        switch (id)
        {
            case 1 or 2:
                EnbBridgeInterfaceMesh.PlaySound("Roll_Select02b.wav"u8);
                Tell(SayNo, 0);
                return true;
            case 3:
                EnbBridgeInterfaceMesh.PlaySound("Roll_Select02b.wav"u8);
                Tell(SayYes, 0);
                return true;
            case 4:
                EnbBridgeInterfaceMesh.PlaySound("Roll_Select02b.wav"u8);
                AmountB4!.Open();
                Span<byte> text = stackalloc byte[0x14];
                text.Clear();
                if (OfferE0 > 0)
                {
                    // The low half, by "%d".
                    var number = new EnbCrtSnprintf(text, "%d\0"u8);
                    number.Int((int)OfferE0);
                    number.End();
                }
                AmountB4.SetText(text);
                SetButtons(false);
                return true;
            default:
                return false;
        }
    }

    /// <summary>Not in the original client: the player agrees, without the button and its sound.</summary>
    internal void Agree() => Tell(SayYes, 0);

    private void Tell(int what, int value) => Client40!.GetSClient()!.SendPlayerAction(what, Client40.PartnerId1134, value);

    /// <summary>vt+0x7C 005E2F00(view, open) (RET 8; decompile): its windows go with it; the one for the money does not open.</summary>
    public override void SetView(EnbUiView? view, bool open)
    {
        AmountB4?.SetView(view, false);
        MineAC?.SetView(view, open);
        TheirsB0?.SetView(view, open);
        base.SetView(view, open);
    }

    /// <summary>005E2F70(yes) (thunk 004029FF, RET 4; decompile): the player's yes stands, or no more.</summary>
    public void SetConfirmed(bool yes)
    {
        ConfirmedDD = yes;
        (Told, Changes) = (yes ? 1 : 0, Changes + 1);
        EnbAttachedTexts.Instance!.Get(ToldText, Mesh84.Model1C).SetTextWidgetText(yes ? "Awaiting Trade Confirmation\0"u8 : "\0"u8, 0);
    }

    /// <summary>005E3050(yes) (thunk 00401F0A, RET 4; decompile): the other one's. It is the same text.</summary>
    public void SetOtherConfirmed(bool yes)
    {
        OtherConfirmedDE = yes;
        (Told, Changes) = (yes ? 2 : 0, Changes + 1);
        EnbAttachedTexts.Instance!.Get(ToldText, Mesh84.Model1C).SetTextWidgetText(yes ? "Trade has been confirmed\0"u8 : "\0"u8, 0);
    }

    /// <summary>005E3130 (thunk 00415127; decompile): it is done; two seconds later the window closes.</summary>
    public void SetDone()
    {
        EnbAttachedTexts.Instance!.Get(ToldText, Mesh84.Model1C).SetTextWidgetText("Trading has successfully completed.\0"u8, 0);
        ClosesD8 = 2f;
        (Told, Changes) = (3, Changes + 1);
        SetButtons(false);
    }

    private static long GetMoney(EnbAuxDataObject* tree, byte* name)
    {
        EnbAuxDataName key = default;
        key.Construct(name);
        var money = EnbAuxDataTrees.FindUInt64(tree, &key);
        return money != null && money->Property.State != 0 ? (long)money->Value : 0;
    }

    /// <summary>005E3340 (decompile): what the player has, what the player lays down, what the other one does; without commas, and shown.</summary>
    private void ShowMoney()
    {
        ShowMoney("CREDITS_TRADE00\0"u8, GetMoney(Client40!.GetSClient()!.PlayerTree12C0, s_money));
        ShowMoney("CRED1_TRADE00\0"u8, OfferE0);
        if (Client40.GetObject1134() is { } other) ShowMoney("CRED2_TRADE00\0"u8, GetMoney(other.AuxDataTree, s_tradeMoney));
    }

    private void ShowMoney(ReadOnlySpan<byte> name, long money)
    {
        Span<byte> number = stackalloc byte[EnbNumberText.Size];
        EnbNumberText.Write(money, false, number);
        var text = EnbAttachedTexts.Instance!.Get(name, Mesh84.Model1C);
        text.SetTextWidgetText(number, 0);
        text.SetHidden(false);
    }

    /// <summary>005E3750(on) (RET 4; decompile): the buttons can be used and the slots are open, or neither.</summary>
    private void SetButtons(bool on)
    {
        foreach (var button in _buttonsBC) button!.SetEnabled(on);
        if (on)
        {
            if (!MineAC!.Open7C) MineAC.Open();
            if (!TheirsB0!.Open7C) TheirsB0.Open();
        }
        else
        {
            if (MineAC!.Open7C) MineAC.Close();
            if (TheirsB0!.Open7C) TheirsB0.Close();
        }
    }

    private static bool IsNew(EnbAuxDataObject* tree, byte* name)
    {
        EnbAuxDataName key = default;
        key.Construct(name);
        var property = EnbAuxDataLookup.Of(tree)->Find(&key);
        return property != null && property->State > 1;
    }

    /// <summary>SynchronizePlayerTradeState 005E37F0 (raw): what the player lays down is another with this update: the server is told that a yes does not count any more. Then, and when the other one's money is new, the money is written.</summary>
    private void StepData()
    {
        if (Client40!.GetSClient()?.GetPlayerObject() is not { } player || player.AuxDataTree == null) return;
        if (IsNew(player.AuxDataTree, s_playerTrade) || IsNew(player.AuxDataTree, s_tradeMoney)) Tell(SayChanged, 0);
        else
        {
            if (Client40.GetObject1134() is not { } other) return;
            EnbAuxDataName key = default;
            key.Construct(s_tradeMoney);
            var money = EnbAuxDataTrees.FindUInt64(other.AuxDataTree, &key);
            if (money == null || money->Property.State < 2) return;
        }
        ShowMoney();
    }

    /// <summary>HandleTradeMoneyInput 005E39F0 (decompile): the player has typed how much: not more than there is, what is laid down already counted in; else the chat says so.</summary>
    private void StepAmount()
    {
        if (AmountB4 is not { Open7C: true, ResultC0: not 0 } asked) return;
        if (asked.ResultC0 == 2)
        {
            byte* typed = asked.CopyText();
            long amount = EnbCrtCType.Installed.Atoi(EnbGadget.TextOf(typed), 0);
            EnbRetailHeap.FreeMemory(typed); // retail does not
            var sclient = Client40!.GetSClient()!;
            if (GetMoney(sclient.PlayerTree12C0, s_money) + OfferE0 >= amount)
            {
                OfferE0 = amount;
                Tell(SayMoney, (int)amount);
                ShowMoney();
            }
            else
                fixed (byte* text = "Insufficient credits.\0"u8) sclient.AddChatMessage(0x11, text, false);
        }
        asked.Close();
        SetButtons(true);
    }
}
