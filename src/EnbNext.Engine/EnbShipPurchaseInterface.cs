using System.Numerics;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>What the two windows in which looks are bought, of a ship and of a person, have of the station's view (their +0x230, from the view's vt+0x30).</summary>
public interface IEnbStationShop
{
    /// <summary>The sclient's +0x1338 (+0x4C of the view): what the ships and the metals mirror.</summary>
    EnbEnvironmentMap? Mirror1338 { get; }
    /// <summary>FindAvatarAppearanceByObjectId of the sclient's +0x112C: the player's own looks, whose race (+0x10) and profession (+0x14) the ship has.</summary>
    EnbClientAvatarData? PlayerLooks { get; }
    /// <summary>0069DC40 and 0069DC60: the model "FE_COMP1" behind the window comes, or goes.</summary>
    void ShowBackground(bool on);
    /// <summary>0069F440: the window that is open closes, and the player stands in the station again.</summary>
    void CloseInterface();
    /// <summary>In 0054EC30: the player has bought these looks: the sclient's avatar of +0x112C goes and is made anew with them (0074C3B0), and the room shows him so (006435E0).</summary>
    void TakeLooks(EnbClientAvatarData looks);
}

/// <summary>The window of a station in which the looks of the ship are bought (0x4D0 bytes, vtable 00AF77F0; ui_ship_cust.cpp 006181B0..0061F8E0), a model with four pages, BUY_SHIP01 to 04: hull and
/// wings, paint, insignia, name. The server sends the ship as it is, what each change costs and how good its parts are (<see cref="Begin"/>); until then nothing can be done. What the changes cost together
/// and what the player has stands there; he is asked before the ship is sent, or told that there is nothing to buy or that he has too little. Type: base +0xAC, +0x4D0. <para>A near copy of <see
/// cref="EnbShipCreationInterface"/>, in retail too: only the ship itself (<see cref="EnbShipModel"/>) is shared there. The numbers of the actions are other ones, nine insignia stand on a page, there is
/// no chance and no narrator, and the metals turn by matrices of their own, for a bone that is moved puts all parts back.</para> <para>Not called: 0061F1D0. The map of the buttons (+0x2EC) is an
/// array here, as there.</para></summary>
public sealed unsafe class EnbShipPurchaseInterface : EnbMeshWindow, IEnbServerShipLooks
{
    /// <summary>00B896B8: ui_ship_cust.cpp; 00BB0A68: recustomization_cost.cpp.</summary>
    private const uint File = 0x00B896B8, CostFile = 0x00BB0A68;
    /// <summary>The pages (+0x2E8).</summary>
    public const int PageHull = 0, PagePaint = 1, PageInsignia = 2, PageName = 3;
    /// <summary>What a button does. The nine insignia are 0x1C to 0x24.</summary>
    public const int ActionHullTab = 1, ActionInsigniaTab = 2, ActionNameTab = 3, ActionPaintTab = 4, ActionBuy = 5, ActionCancel = 6, ActionHullLeft = 7, ActionHullRight = 8, ActionWingLeft = 9,
        ActionWingRight = 10, ActionTurnUp = 0xB, ActionTurnDown = 0xC, ActionTurnLeft = 0xD, ActionTurnRight = 0xE, ActionFlat = 0xF, ActionGlossy = 0x10, ActionMetal = 0x11, ActionPrimary = 0x14,
        ActionSecondary = 0x15, ActionPaintHull = 0x16, ActionPaintWing = 0x17, ActionPaintProfession = 0x18, ActionPaintEngine = 0x19, ActionName = 0x1A, ActionEscape = 0x1B, ActionInsignia = 0x1C,
        ActionInsigniaBack = 0x28, ActionInsigniaOn = 0x29, ActionPanLeft = 0x2A, ActionPanRight = 0x2B, ActionPanUp = 0x2C, ActionPanDown = 0x2D, ActionZoomIn = 0x2E, ActionZoomOut = 0x2F,
        ActionPan = 0x30, ActionTurn = 0x31, ActionPalette = 0x32;
    private const int ActionShip = 0x33, ActionNameBox = 0x35, ActionCount = 0x32;
    /// <summary>How many insignia are shown at a time.</summary>
    public const int InsigniaShown = 9;
    private const int Metals = 3;
    /// <summary>The number of the action "a window for looks is open" (0x4E).</summary>
    private const int StationAction = 0xB;
    /// <summary>00AF77B4, 00AF77B8, 00AF77BC.</summary>
    private const float TurnSpeed = 1f, PanSpeed = 1f, ZoomSpeed = 1f;
    /// <summary>00AEFBE0.</summary>
    private const float Dimmed = 0.33f;
    /// <summary>The most characters of a name.</summary>
    public const int MostCharacters = 0x19;

    /// <summary>00B894A0 and 00B894A4, by page.</summary>
    private static readonly string[] s_models = ["BUY_SHIP01", "BUY_SHIP02", "BUY_SHIP03", "BUY_SHIP04"];
    private static readonly byte[][] s_layouts = [T("fa_buy_ship01.ini"), T("fa_buy_ship02.ini"), T("fa_buy_ship03.ini"), T("fa_buy_ship04.ini")];
    /// <summary>00B894C0 and 00B894CC.</summary>
    private static readonly byte[][] s_hullTexts = [T("HULL00_buy_ship01"), T("HULL01_buy_ship01"), T("HULL02_buy_ship01")], s_wingTexts = [T("WING00_buy_ship01"), T("WING01_buy_ship01"), T("WING02_buy_ship01")];
    /// <summary>What 0061E8E0 writes on each page: what the player has, what it costs, the ship's name.</summary>
    private static readonly byte[][] s_credits = [T("credits_buy_ship01"), T("credits_buy_ship02"), T("credits_buy_ship03"), T("credits_buy_ship04")];
    private static readonly byte[][] s_costs = [T("cost_buy_ship01"), T("cost_buy_ship02"), T("cost_buy_ship03"), T("cost_buy_ship04")];
    private static readonly byte[][] s_names = [T("HULL_buy_ship01"), T("Paint_buy_ship02"), T("insignia_buy_ship03"), T("Ship_buy_ship04")];
    private static readonly string[] s_metals = ["METAL00", "METAL01", "METAL02"];
    private static readonly byte* s_money = EnbInternedText.Intern("Money"u8);
    private static ReadOnlySpan<byte> NameText => "NAME_buy_ship04\0"u8;
    private static ReadOnlySpan<byte> NoneText => "NONE_buy_ship03\0"u8;
    private static ReadOnlySpan<byte> AskToBuy => "SHIP_CONFIRMATION\0"u8;
    private static ReadOnlySpan<byte> NeedFunds => "NEED_FUNDS\0"u8;
    private static ReadOnlySpan<byte> NoChanges => "NO_CHANGES\0"u8;

    private static byte[] T(string name) => System.Text.Encoding.ASCII.GetBytes(name + "\0");

    /// <summary>What 0061BD80 makes a button of: the action, the part of the model, its text or none, the group of which one is chosen, and its key.</summary>
    private readonly record struct Entry(int Action, string Part, byte[]? Text = null, int Group = 0, ushort Key = 0);

    private static readonly Entry[] s_tabs =
    [
        new(ActionHullTab, "HULL_TAB", T("hull_tab_buy_ship")), new(ActionInsigniaTab, "INSIGNIA_TAB", T("insignia_tab_buy_ship")), new(ActionNameTab, "NAME_TAB", T("name_tab_buy_ship")),
        new(ActionPaintTab, "PAINT_TAB", T("paint_tab_buy_ship")),
    ];
    private static readonly Entry[] s_turns =
    [
        new(ActionTurnUp, "TURN_UP"), new(ActionTurnDown, "TURN_DOWN"), new(ActionTurnLeft, "TURN_LEFT"), new(ActionTurnRight, "TURN_RIGHT"), new(ActionPanLeft, "PAN_LEFT"), new(ActionPanRight, "PAN_RIGHT"),
        new(ActionPanUp, "PAN_UP"), new(ActionPanDown, "PAN_DOWN"), new(ActionZoomIn, "ZOOM_IN"), new(ActionZoomOut, "ZOOM_OUT"), new(ActionPan, "PAN"), new(ActionTurn, "TURN"),
    ];
    private static readonly Entry[][] s_pages =
    [
        [
            new(ActionBuy, "REVIEW", T("review_buy_ship01"), 0, 0xD), new(ActionCancel, "CANCEL", T("cancel_buy_ship01")), new(ActionHullLeft, "HULL_LEFT"), new(ActionHullRight, "HULL_RIGHT"),
            new(ActionWingLeft, "WING_LEFT"), new(ActionWingRight, "WING_RIGHT"),
        ],
        [
            new(ActionBuy, "REVIEW_CHANGE", T("review_buy_ship02"), 0, 0xD), new(ActionCancel, "CANCEL", T("cancel_buy_ship02")), new(ActionGlossy, "GLOSSY", T("glossy_buy_ship02"), 4),
            new(ActionFlat, "FLAT", T("flat_buy_ship02"), 4), new(ActionMetal, "METAL00"), new(ActionMetal + 1, "METAL01"), new(ActionMetal + 2, "METAL02"), new(ActionPrimary, "PRIMARY", T("primary_buy_ship02"), 3),
            new(ActionSecondary, "SECONDARY", T("secondary_buy_ship02"), 3), new(ActionPaintHull, "HULL", T("hull_buy_ship02"), 1), new(ActionPaintWing, "WING", T("wing_buy_ship02"), 1),
            new(ActionPaintProfession, "PROFESSION", T("profession_buy_ship02"), 1), new(ActionPaintEngine, "ENGINE", T("engine_buy_ship02"), 1),
        ],
        [
            new(ActionBuy, "REVIEW_CHANGE", T("review_buy_ship03"), 0, 0xD), new(ActionCancel, "CANCEL", T("cancel_buy_ship03")), new(ActionInsigniaBack, "LEFT"), new(ActionInsigniaOn, "RIGHT"),
            new(ActionInsignia, "D00", T("NONE_buy_ship03"), 2), new(ActionInsignia + 1, "D01", null, 2), new(ActionInsignia + 2, "D02", null, 2), new(ActionInsignia + 3, "D03", null, 2),
            new(ActionInsignia + 4, "D04", null, 2), new(ActionInsignia + 5, "D05", null, 2), new(ActionInsignia + 6, "D06", null, 2), new(ActionInsignia + 7, "D07", null, 2), new(ActionInsignia + 8, "D08", null, 2),
        ],
        [
            new(ActionBuy, "CONFIRM", T("review_buy_ship04"), 0, 0xD), new(ActionCancel, "CANCEL", T("cancel_buy_ship04")), new(ActionName, "ENTER_NAME", T("NAME_buy_ship04")),
        ],
    ];
    private static readonly string[] s_insignia = ["D00", "D01", "D02", "D03", "D04", "D05", "D06", "D07", "D08"];

    private static readonly EnbSignalHandler<EnbFlashingGadgetEvent> s_onFlash =
        static (object target, ref EnbFlashingGadgetEvent e, nuint key, object? sender) => ((EnbShipPurchaseInterface)target).OnFlash(ref e);

    /// <summary>A button of the page (a node of the map +0x2EC, from its +0x10).</summary>
    public struct Button
    {
        /// <summary>+0; the window's list owns it.</summary>
        public EnbUiButtonGadget? Gadget00;
        /// <summary>+0xC.</summary>
        public byte[]? Text0C;
        /// <summary>+0x12.</summary>
        public int Group12;
        /// <summary>+0x14: the chosen one of its group.</summary>
        public bool Chosen14;
    }

    /// <summary>+0xAC: the ship as the player makes it.</summary>
    public readonly EnbShipModel ShipAC;
    /// <summary>+0x230.</summary>
    public readonly IEnbStationShop Station230;
    /// <summary>+0x235: the player is asked something.</summary>
    public bool Asked235;
    /// <summary>+0x237: another page, +0x239: the window is left, in the next frame; +0x23C 5 bought, 0 not.</summary>
    public bool Turns237, Leaves239;
    public int Way23C;
    /// <summary>+0x240: "BLACK.TGA", counted.</summary>
    public EnbTextureClass? Black240;
    /// <summary>+0x244: how far each metal is turned.</summary>
    public readonly EnbMatrix3D[] Turned244 = [EnbMatrix3D.Identity, EnbMatrix3D.Identity, EnbMatrix3D.Identity];
    /// <summary>+0x2D4, +0x2D8, +0x2DC: the metals, on the page of the paint; not counted.</summary>
    public readonly EnbRenderObjClass?[] Metals2D4 = new EnbRenderObjClass?[Metals];
    /// <summary>+0x2E0.</summary>
    public EnbShipPip? Pip2E0;
    /// <summary>+0x2E8: the page.</summary>
    public int Page2E8 = PageHull;
    /// <summary>+0x2EC: the buttons of the page, by what they do.</summary>
    public readonly Button[] Buttons2EC = new Button[ActionCount];
    /// <summary>+0x2FC: the page's texts and layout are there.</summary>
    public bool Loaded2FC;
    /// <summary>+0x300: the palette; +0x304 its picture, counted.</summary>
    public EnbLooksField Palette300 = EnbLooksField.Empty;
    public EnbTextureClass? Picture304;
    /// <summary>+0x308: the box of the name; the window's list owns it.</summary>
    public EnbTextGadget? Name308;
    /// <summary>+0x30C, +0x310: the part whose paint is changed, and which of its colours, as in <see cref="EnbShipCreationInterface.Part258"/>.</summary>
    public int Part30C, Colour310;
    /// <summary>+0x314: the first insignia that is shown; +0x318 the chosen one: 0 none.</summary>
    public int First314, Insignia318;
    /// <summary>+0x320: what the player has; +0x328 what the changes cost.</summary>
    public long Money320, Cost328;
    /// <summary>+0x330.</summary>
    public EnbDecalDefinitionManager? Decals330;
    /// <summary>+0x334: the server has sent the ship.</summary>
    public bool Known334;
    /// <summary>+0x338: what each of the twelve changes costs.</summary>
    public readonly int[] Costs338 = new int[EnbNext.Engine.Packets.EnbShipCustomizeData.Count];
    /// <summary>+0x36C: the ship as it was; on the retail heap.</summary>
    public EnbShipData* Before36C;

    private EnbRenderObjClass? Model => Mesh84.Model1C;
    private EnbShipData* Data => ShipAC.Data;
    private ref EnbShipPaint Paint => ref Data->Parts[Part30C * 2 + Colour310];

    /// <summary>006181B0(the station's view, layer) (RET 8). The station attaches it, then <see cref="Load"/>, then SetView(view, true) (0069F8F0, case 0xD). While it is there every texture is loaded at once
    /// (00BB9654).</summary>
    public EnbShipPurchaseInterface(EnbUiView view, in EnbRenderLayer layer, IEnbStationShop station) : base(new EnbBridgeInterfaceMesh(s_models[0], 1), view, in layer, 0x4D0)
    {
        Station230 = station;
        ShipAC = new EnbShipModel();
        Before36C = EnbRetailHeap.AllocateMemory<EnbShipData>();
        EnbShipData.Construct(Before36C);
        EnbW3DAssetManager.Instance!.Dx8!.InGame = false;
    }

    /// <summary>vt+0x54 00618CA0 (raw): a ship of the player's race and profession, which is not to be seen before the server has sent the real one; the server is told that the window is open.</summary>
    public override void Load()
    {
        Station230.ShowBackground(true);
        var sort = new EnbLocalInterfaceSort(this);
        try
        {
            var assets = EnbW3DAssetManager.Instance!;
            EnbShipData.Construct(Data);
            if (Station230.PlayerLooks is { } looks) // retail does not ask
            {
                Data->SetRace(looks.ReadInt32(0x10));
                Data->ResetPaints();
                Data->SetProfession(looks.ReadInt32(0x14));
            }
            Insignia318 = Data->Field44 == EnbShipModel.NoDecal ? 0 : Data->Field44 + 1;
            var pip = Pip2E0 = new EnbShipPip(EnbShipPip.Ship);
            pip.Init(View48);
            pip.SetLights(0);
            pip.SetLastSortGroup(true);
            pip.Place(new Vector2(640f, 480f), Vector2.Zero, 0x1C);
            Gadgets64.Add(pip, ActionShip, View48);
            Decals330 = new EnbDecalDefinitionManager(assets, EnbGameFiles.Factory);
            AddKey(0x1B, ActionEscape);
            ShowPage(Page2E8);
            ShowMoney(true);
            EnbWW3D.MeshRenderer!.Invalidate();
            EnbSignalMap.Interface.Connect(0, this, s_onFlash);
            Client40?.GetSClient()?.SendStationAction(StationAction, 0);
        }
        finally
        {
            sort.Close();
        }
    }

    /// <summary>vt+0x58 005BB550. (<see cref="Load"/> has opened it when the station does so: retail puts the model into the scene a second time then, and it is never freed.)</summary>
    public override void Open()
    {
        if (!Open7C) OpenMesh();
    }

    private void AddKey(ushort key, int action)
    {
        var e = new EnbInputEvent { Key = key };
        Keys4C.Add(in e, action);
    }

    /// <summary>vt+0 00618540 -> 006186A0 (raw).</summary>
    protected override void Destruct()
    {
        EnbW3DAssetManager.Instance!.Dx8!.InGame = true;
        Station230.ShowBackground(false);
        CloseMesh();
        if (Pip2E0 is { } pip)
        {
            pip.TakeOut();
            pip.Clear();
            Gadgets64.Remove(pip);
            Pip2E0 = null;
        }
        if (Name308 is not null) Gadgets64.Remove(Name308);
        Name308 = null;
        DropButtons();
        DropTexts();
        Let(ref Picture304);
        Palette300.Release();
        Let(ref Black240);
        Decals330?.Destroy();
        Decals330 = null;
        EnbSignalMap.Interface.Disconnect(0, this, s_onFlash);
        ShipAC.Release();
        EnbRetailHeap.FreeMemory(Before36C);
        Before36C = null;
        base.Destruct();
    }

    private static void Let(ref EnbTextureClass? texture)
    {
        texture?.ReleaseRef();
        texture = null;
    }

    private void DropButtons()
    {
        foreach (ref var button in Buttons2EC.AsSpan())
        {
            if (button.Gadget00 is not null) Gadgets64.Remove(button.Gadget00);
            button = default;
        }
    }

    private void DropTexts()
    {
        if (!Loaded2FC) return;
        EnbAttachedTexts.Instance!.Remove(Model);
        EnbInterfaceLayoutMap.Instance!.Release(EnbGameFiles.Factory, s_layouts[Page2E8]);
        Loaded2FC = false;
    }

    // ---- what the server says ----

    void IEnbServerShipLooks.Start(EnbRecustomizeShipStartPacket* packet) => Begin(&packet->Ship, new ReadOnlySpan<int>(packet->Customize.Values, EnbShipCustomizeData.Count),
        (int)packet->Field1A4, (int)packet->Field1A8, (int)packet->Field1AC, (int)packet->Field1B0);

    /// <summary>0061F250(ship, costs, the levels of hull, wings, profession and engine) (RET 0x18; raw), from the packet 0x81 (0073F4B0): the ship as it is, and what may be bought.</summary>
    public void Begin(EnbShipData* ship, ReadOnlySpan<int> costs, int hull, int wing, int profession, int engine)
    {
        ShipAC.HullLevel174 = hull;
        ShipAC.WingLevel178 = wing;
        ShipAC.ProfessionLevel17C = profession;
        ShipAC.EngineLevel180 = engine;
        Known334 = true;
        *Before36C = *ship;
        *Data = *ship;
        // A ship without an insignia leaves the one the window had: there is none then.
        if (Data->Field44 != EnbShipModel.NoDecal) Insignia318 = Data->Field44 >= 0 ? Data->Field44 + 1 : Data->Field44;
        costs.CopyTo(Costs338);
        MakeShip();
        PaintShip();
        SetDecal();
        ShipAC.SetName();
        if (Page2E8 == PageHull) ShowStyles();
    }

    /// <summary>0061F180: 00849AC0(before, now) (RET 8; by decompile): what each of the twelve changes costs is added: hull, wings, the two colours of the hull, the wings, the part of the profession and the
    /// engines, the name with its colour, the insignia. One that costs nothing is reported ("Costs.Per_Cost[slot] == 0" 00BB0A28, line 0xFC).</summary>
    private void CountCost()
    {
        if (!Known334) return;
        int cost = 0;
        for (int i = 0; i < Costs338.Length; i++)
        {
            if (!IsChanged(i)) continue;
            if (Costs338[i] == 0) EnbRetailReport.ReportFailIfTriggered(0x00BB0A28, CostFile, 0xFC);
            cost = unchecked(cost + Costs338[i]);
        }
        Cost328 = cost;
    }

    /// <summary>00849B90(which, before, now) with 0084A150 (by decompile): the same metal twice is no change, whatever colour lies under it.</summary>
    private bool IsChanged(int which)
    {
        EnbShipData* a = Before36C, b = Data;
        switch (which)
        {
            case 0:
                return a->Hull != b->Hull;
            case 1:
                return a->Wing != b->Wing;
            case 10:
                if (!new ReadOnlySpan<byte>(a->Name, 0x19).SliceToEnd().SequenceEqual(new ReadOnlySpan<byte>(b->Name, 0x19).SliceToEnd())) return true;
                return a->NameColour[0] != b->NameColour[0] || a->NameColour[1] != b->NameColour[1] || a->NameColour[2] != b->NameColour[2];
            case 11:
                return a->Field44 != b->Field44;
        }
        int part = (which - 2) / 2;
        int place = (part == 1 ? 2 : part == 2 ? 1 : part) * 2 + (which & 1);
        ref var p = ref a->Parts[place];
        ref var q = ref b->Parts[place];
        if (p.Field1C == q.Field1C && p.Field1C != -1) return false;
        return p.Colour[0] != q.Colour[0] || p.Colour[1] != q.Colour[1] || p.Colour[2] != q.Colour[2] || p.Field18 != q.Field18 || p.Field1C != q.Field1C;
    }

    // 0061B0F0 and 0061B130: the ship in its paint, or with its insignia, and what that costs.
    private void PaintShip()
    {
        ShipAC.Paint(Station230.Mirror1338);
        CountCost();
    }

    private void SetDecal()
    {
        ShipAC.SetDecal(Insignia318, Decals330);
        CountCost();
    }

    /// <summary>0061AFC0: made anew, once the server has sent it.</summary>
    private void MakeShip()
    {
        if (!Known334) return;
        ShipAC.Build(Station230.Mirror1338, Insignia318, Decals330);
        if (Pip2E0 is { } pip && ShipAC.Hull160 is { } hull) // retail does not ask
        {
            if (pip.Object54 is null)
            {
                var sort = new EnbLocalInterfaceSort(this);
                try { pip.SetObject(hull); }
                finally { sort.Close(); }
            }
            else pip.Exchange(hull);
        }
        CountCost();
    }

    // ---- the pages ----

    /// <summary>0061BD80(page) (RET 4; raw): as 00625A60 of the other window, but it is open before the page's tab begins to flash.</summary>
    private void ShowPage(int page)
    {
        var sort = new EnbLocalInterfaceSort(this);
        try
        {
            Close();
            DropButtons();
            DropTexts();
            if (Page2E8 == PagePaint) Metals2D4.AsSpan().Clear();
            else if (Page2E8 == PageInsignia) Let(ref Black240);
            else if (Page2E8 == PageName)
            {
                if (Name308 is not null) Gadgets64.Remove(Name308);
                Name308 = null;
            }
            if (Palette300.Gadget00 is not null) Gadgets64.Remove(Palette300.Gadget00);
            Palette300.Release();
            Mesh84.Load(s_models[page], 1);
            EnbInterfaceLayoutMap.Instance!.Load(EnbGameFiles.Factory, s_layouts[page]);
            // Not as in retail, which goes on without the model and ends.
            if (Model is { } model)
            {
                EnbAttachedTexts.Instance!.Add(model);
                Page2E8 = page;
                Loaded2FC = true;
                MakeButtons(model, s_tabs);
                MakeButtons(model, s_pages[page]);
                MakeButtons(model, s_turns);
                MakePage(model);
            }
            EnbWW3D.MeshRenderer!.Invalidate();
            ShowMoney(true);
        }
        finally
        {
            sort.Close();
        }
    }

    private void MakePage(EnbRenderObjClass model)
    {
        switch (Page2E8)
        {
            case PageHull:
                Open();
                Choose(ActionHullTab);
                ShowChosen();
                break;
            case PagePaint:
                for (int i = 0; i < Metals; i++) Metals2D4[i] = Buttons2EC[ActionMetal + i].Gadget00?.Object30;
                MakePalette(model, "fa_ship_color.tga");
                Open();
                Choose(ActionPaintTab);
                MovePuller();
                ShowChosen();
                break;
            case PageInsignia:
                var black = EnbW3DAssetManager.Instance!.GetTexture("BLACK.TGA", 0, 0, true);
                Black240?.ReleaseRef();
                Black240 = black;
                Open();
                Choose(ActionInsigniaTab);
                int last = Decals330!.TextureCount - (InsigniaShown - 1);
                First314 = Insignia318 < 0 ? 0 : last < Insignia318 ? last : Insignia318;
                ShowInsignia();
                ShowChosen();
                break;
            case PageName:
                MakePalette(model, "fa_name_color.tga");
                var box = Name308 = new EnbTextGadget(this, MostCharacters, NameText, model, EnbTextGadget.Scrolls | 0x2C0, null); // 00B08CB8 | 00B08CC4
                box.Left78 = 10f;
                box.SetView(in Layer88);
                Gadgets64.Add(box, ActionNameBox, View48);
                Open();
                Choose(ActionNameTab);
                if (Data->Name[0] != 0)
                {
                    HideNameText();
                    box.SetText(Data->Name, false);
                }
                break;
        }
    }

    /// <summary>0061ADA0(action, part, text, key, group) (RET 0x14; raw).</summary>
    private void MakeButtons(EnbRenderObjClass model, Entry[] entries)
    {
        foreach (var entry in entries)
        {
            if (model.GetSubObjectByName(entry.Part) is not { } part) continue; // retail does not ask
            EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(part, false);
            var gadget = new EnbUiButtonGadget(part, in Layer88, 0x55, EnbButtonGadget.DimsHeld | EnbButtonGadget.DimsOff);
            Buttons2EC[entry.Action] = new Button { Gadget00 = gadget, Text0C = entry.Text, Group12 = entry.Group };
            Gadgets64.Add(gadget, entry.Action, View48);
            if (entry.Key != 0) AddKey(entry.Key, entry.Action);
            part.ReleaseRef();
        }
    }

    private void HideNameText()
    {
        var text = EnbAttachedTexts.Instance!.Get(NameText, Model);
        if (!text.IsHidden()) text.SetHidden(true);
    }

    /// <summary>0061AC20(on) (RET 4; raw).</summary>
    private void SetReady(bool on)
    {
        foreach (ref readonly var button in Buttons2EC.AsSpan())
        {
            if (button.Gadget00 is not { } gadget) continue;
            gadget.SetEnabled(on);
            if (button.Text0C is null) continue;
            var text = EnbAttachedTexts.Instance!.Get(button.Text0C, Model);
            text.Field2FC = on ? 1f : Dimmed;
            text.Byte4C5 = 0;
        }
        Palette300.Gadget00?.SetEnabled(on);
        Pip2E0?.SetEnabled(on);
    }

    /// <summary>0061BAC0(action) (RET 4) and 0061BCE0(group).</summary>
    private void Choose(int action)
    {
        ref var chosen = ref Buttons2EC[action];
        if (chosen.Gadget00 is not { } gadget) return; // retail makes an entry without a gadget and ends
        ChooseNone(chosen.Group12);
        gadget.Flags2C |= 0x800;
        gadget.StartFlash(false, null);
        chosen.Chosen14 = true;
    }

    private void ChooseNone(int group)
    {
        foreach (ref var button in Buttons2EC.AsSpan())
        {
            if (button.Gadget00 is not { } gadget || button.Group12 != group) continue;
            gadget.Flags2C &= ~0x800u;
            gadget.StopFlash();
            button.Chosen14 = false;
        }
    }

    // The names of the hull and of the wings.
    private void ShowStyles()
    {
        ShowOne(s_hullTexts, Data->Hull, Model);
        ShowOne(s_wingTexts, Data->Wing, Model);

        static void ShowOne(byte[][] names, int which, EnbRenderObjClass? model)
        {
            for (int i = 0; i < names.Length; i++)
            {
                var text = EnbAttachedTexts.Instance!.Get(names[i], model);
                if (text.IsHidden() != (i != which)) text.SetHidden(i != which);
            }
        }
    }

    /// <summary>0061D260 (raw): what is chosen on the page, as 006277A0.</summary>
    private void ShowChosen()
    {
        switch (Page2E8)
        {
            case PageHull:
                ShowStyles();
                Choose(ActionHullTab);
                break;
            case PagePaint:
                Choose(Colour310 == 0 ? ActionPrimary : ActionSecondary);
                Choose(Paint.Field18 == 0 ? ActionGlossy : ActionFlat);
                if ((uint)Part30C < 4) Choose(Part30C switch { 0 => ActionPaintHull, 1 => ActionPaintProfession, 2 => ActionPaintWing, _ => ActionPaintEngine });
                bool painted = Paint.Field1C == -1;
                Palette300.Puller04?.SetHidden(!painted);
                Buttons2EC[ActionGlossy].Gadget00?.SetEnabled(painted);
                Buttons2EC[ActionFlat].Gadget00?.SetEnabled(painted);
                Choose(ActionPaintTab);
                break;
            case PageInsignia:
                Enable(ActionInsigniaOn, CanGoOn);
                Enable(ActionInsigniaBack, First314 != 0);
                Choose(ActionInsigniaTab);
                break;
            case PageName:
                Choose(ActionNameTab);
                break;
        }

        void Enable(int action, bool on)
        {
            if (Buttons2EC[action].Gadget00 is { } gadget && gadget.IsEnabled() != on) gadget.SetEnabled(on);
        }
    }

    private bool CanGoOn => (uint)First314 < unchecked((uint)(Decals330!.TextureCount - (InsigniaShown - 1)));

    /// <summary>0061DBF0 (raw): nine insignia from <see cref="First314"/> on.</summary>
    private void ShowInsignia()
    {
        if (Model is not { } model) return;
        ChooseNone(2);
        var none = EnbAttachedTexts.Instance!.Get(NoneText, model);
        if (!none.IsHidden()) none.SetHidden(true);
        for (int i = 0; i < InsigniaShown; i++)
        {
            if (model.GetSubObjectByName(s_insignia[i]) is not { } part) continue;
            int number = First314 + i;
            if (number == 0)
            {
                if (none.IsHidden()) none.SetHidden(false);
                EnbClientAvatarObject.ReplaceMaterialTexture(part, Black240, 0);
            }
            else
            {
                var texture = Decals330!.GetTexture(number - 1);
                EnbClientAvatarObject.ReplaceMaterialTexture(part, texture, 0);
                if (number == Insignia318) Choose(ActionInsignia + i);
                texture?.ReleaseRef();
            }
            part.ReleaseRef();
        }
    }

    // ---- the palette ----

    /// <summary>0061B760 (raw). A picture that is missing is asserted ("ColorSliderTexture" 00B896EC, line 0x454).</summary>
    private void MakePalette(EnbRenderObjClass model, string picture)
    {
        Palette300 = EnbLooksField.Empty;
        if (model.GetSubObjectByName("COLOR_PALETTE") is not { } part) return; // retail does not ask
        EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(part, false);
        var texture = EnbW3DAssetManager.Instance!.GetTexture(picture, 0, 0, true);
        Picture304?.ReleaseRef();
        Picture304 = texture;
        if (texture is null) EnbRetailReport.ReportAssertionFailure(0x00B896EC, File, 0x454);
        EnbClientAvatarObject.ReplaceMaterialTexture(part, texture, 0);
        Palette300.Gadget00 = new EnbMovingButtonGadget(part, null, in Layer88, 0, 0, 0);
        Palette300.Gadget00.Flags2C |= 0x400;
        Palette300.MoveToGadget();
        part.ReleaseRef();
        Palette300.Puller04 = model.GetSubObjectByName("PULL_COLOR");
        EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(Palette300.Puller04, true);
        Gadgets64.Add(Palette300.Gadget00, ActionPalette, View48, true, true);
        MovePuller();
    }

    /// <summary>0061B580 (raw).</summary>
    private void MovePuller() => Palette300.PutAt(Model, Page2E8 == PagePaint ? new Vector2(Paint.U, Paint.V) : new Vector2(Data->NameU, Data->NameV));

    /// <summary>0061B170 (raw) with 0061B510, once a frame: the colour under the puller, while the player drags it.</summary>
    private void StepPalette()
    {
        if (Page2E8 is not (PagePaint or PageName)) return;
        if (Palette300.Drag(Model, out var at))
        {
            var colour = EnbLooksPicture.GetColour(((EnbMovingButtonGadget)Palette300.Gadget00!).Object30!, at.X, 1f - at.Y);
            if (Page2E8 == PagePaint)
            {
                ref var paint = ref Paint;
                (paint.Colour[0], paint.Colour[1], paint.Colour[2]) = (colour.X, colour.Y, colour.Z);
                (paint.U, paint.V) = (at.X, at.Y);
                PaintShip();
            }
            else
            {
                (Data->NameColour[0], Data->NameColour[1], Data->NameColour[2]) = (colour.X, colour.Y, colour.Z);
                (Data->NameU, Data->NameV) = (at.X, at.Y);
                ShipAC.SetName();
                CountCost();
            }
        }
        (Palette300.Gadget00 as EnbMovingButtonGadget)?.Forget();
    }

    // ---- the frame ----

    /// <summary>vt+0x60 006193A0 (raw).</summary>
    public override void Step()
    {
        if (Name308 is { } box)
        {
            bool changed = box.Changed38;
            box.Changed38 = false;
            if (changed)
            {
                byte* name = box.CopyText();
                var from = new ReadOnlySpan<byte>(name, EnbStringEditor.StrLen(name));
                var to = new Span<byte>(Data->Name, 0x1A);
                if (from.Length > to.Length - 1) from = from[..(to.Length - 1)]; // retail leaves a name of 26 without its end
                from.CopyTo(to);
                to[from.Length] = 0;
                EnbRetailHeap.FreeMemory(name); // retail forgets it
                ShipAC.SetName();
                box.Changed38 = true;
                CountCost();
            }
            box.Update();
        }
        StepScreen();
        if (Pip2E0 is null) return; // the station has let the window go
        StepAnswers();
        Pip2E0.Step();
        StepMetals();
        StepPalette();
        ShowMoney(false);
        base.Step();
    }

    /// <summary>0061A4D0 (raw): the buttons that are held; then the page or the way out that was chosen; whether somebody is asked something.</summary>
    private void StepScreen()
    {
        if (Pip2E0 is { } pip)
        {
            if (Held(ActionTurnRight)) pip.TurnB8.X = TurnSpeed;
            else if (Held(ActionTurnLeft)) pip.TurnB8.X = -TurnSpeed;
            else if (Held(ActionTurnUp)) pip.TurnB8.Y = TurnSpeed;
            else if (Held(ActionTurnDown)) pip.TurnB8.Y = -TurnSpeed;
            else pip.TurnB8 = default;
            if (Held(ActionPanRight)) pip.MoveC0.X = -PanSpeed;
            else if (Held(ActionPanLeft)) pip.MoveC0.X = PanSpeed;
            else if (Held(ActionPanUp)) pip.MoveC0.Y = -PanSpeed;
            else if (Held(ActionPanDown)) pip.MoveC0.Y = PanSpeed;
            else pip.MoveC0 = default;
            pip.ZoomC8 = Held(ActionZoomIn) ? -ZoomSpeed : Held(ActionZoomOut) ? ZoomSpeed : 0f;
        }
        if (Turns237)
        {
            Turns237 = false;
            for (int i = ActionHullTab; i <= ActionPaintTab; i++)
            {
                if (!Buttons2EC[i].Chosen14) continue;
                ShowPage(i switch { ActionHullTab => PageHull, ActionInsigniaTab => PageInsignia, ActionNameTab => PageName, _ => PagePaint });
                return;
            }
            EnbRetailReport.ReportAssertionFailure(0x00B6E944, File, 0x2C8);
        }
        if (Leaves239)
        {
            if (Way23C == 5)
            {
                KeepInsignia();
                Client40?.GetSClient()?.SendShipLooks(Data); // 0061F690
            }
            Station230.CloseInterface();
            if (Pip2E0 is null) return;
        }
        bool asked = (View48?.Object34 as IEnbViewQuestion)?.Open7C ?? false;
        if (asked == Asked235) return;
        Asked235 = asked;
        SetReady(!asked);
        if (!asked) ShowChosen();

        bool Held(int action) => Buttons2EC[action].Gadget00 is { } gadget && (EnbGadget.StickyLeft == gadget || EnbGadget.StickyRight == gadget);
    }

    private void KeepInsignia() => Data->Field44 = Insignia318 > 0 ? Insignia318 - 1 : Insignia318 == 0 ? EnbShipModel.NoDecal : Insignia318;

    /// <summary>0061F0E0: the answers: yes, and the window is left with what was bought; every other one only closes the question.</summary>
    private void StepAnswers()
    {
        if (View48?.Object34 is not IEnbViewQuestion { Open7C: true } question) return;
        int answer = question.TakeAnswer(AskToBuy);
        if (answer != 0)
        {
            if (answer == 1)
            {
                Way23C = 5;
                Leaves239 = true;
            }
            question.Close();
        }
        if (question.TakeAnswer(NeedFunds) != 0) question.Close();
        if (question.TakeAnswer(NoChanges) != 0) question.Close();
    }

    /// <summary>0061EF60 (raw): what has not changed is not bought; what costs more than the player has neither; else he is asked, "Total changes cost %s credits. Proceed with update?" (00B7AC30).</summary>
    private void AskWhetherToBuy()
    {
        if (View48?.Object34 is not IEnbViewQuestion question) return;
        if (Cost328 == 0)
        {
            question.Ask(NoChanges, default, 0x140);
            return;
        }
        if (Money320 < Cost328)
        {
            question.Ask(NeedFunds, default, 0x140);
            return;
        }
        Span<byte> number = stackalloc byte[EnbNumberText.Size];
        int length = EnbNumberText.Write(Cost328, false, number);
        Span<byte> text = stackalloc byte[0x80];
        text.Clear();
        int at = 0;
        Put("Total changes cost "u8, text, ref at);
        Put(number[..length], text, ref at);
        Put(" credits. Proceed with update?"u8, text, ref at);
        question.Ask(AskToBuy, text[..(at + 1)], 0x140);

        static void Put(ReadOnlySpan<byte> from, Span<byte> to, ref int at)
        {
            from.CopyTo(to[at..]);
            at += from.Length;
        }
    }

    /// <summary>0061E8E0(anew) (RET 4; raw), once a frame: "Credits: 1,234,567" when it is another number or for a page that opens; "Cost: 1,234" and the name of the ship, on each page,
    /// in every frame.</summary>
    private void ShowMoney(bool anew)
    {
        if (Model is not { } model || !Loaded2FC) return;
        EnbAuxDataName name = default;
        name.Construct(s_money);
        var money = EnbAuxDataTrees.FindUInt64(Client40?.GetSClient() is { } client ? client.PlayerTree12C0 : null, &name);
        Span<byte> text = stackalloc byte[9 + EnbNumberText.Size];
        if (money != null && (anew ? money->Property.State != 0 : money->Property.State > 1))
        {
            Money320 = (long)money->Value;
            "Credits: "u8.CopyTo(text);
            EnbNumberText.Write(Money320, true, text[9..]);
            EnbAttachedTexts.Instance!.Get(s_credits[Page2E8], model).SetTextWidgetText(text, 0);
        }
        "Cost: "u8.CopyTo(text);
        EnbNumberText.Write(Cost328, true, text[6..]);
        EnbAttachedTexts.Instance!.Get(s_costs[Page2E8], model).SetTextWidgetText(text, 0);
        EnbAttachedTexts.Instance!.Get(s_names[Page2E8], model).SetTextWidgetText(new ReadOnlySpan<byte>(Data->Name, 0x1A), 0);
    }

    /// <summary>0061DF80 (raw): the three metals turn, the chosen one faster; each by its own matrix, which its bone gets too.</summary>
    private void StepMetals()
    {
        if (Model is not { } model || Metals2D4[0] is null && Metals2D4[1] is null && Metals2D4[2] is null) return;
        var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
        float time = EnbX87.MulU32(dx8.TextureClock - dx8.PreviousTextureClock, 0.001f);
        float slow = time * 0.3f, fast = time + time;
        for (int i = 0; i < Metals; i++)
        {
            if (Metals2D4[i] is not { } metal) continue;
            metal.ValidateTransform();
            var place = metal.Transform;
            ref var turned = ref Turned244[i];
            EnbMatrix3D.ApplyRotationC(ref turned, Paint.Field1C == i ? fast : slow);
            int bone = model.GetBoneIndex(s_metals[i]);
            model.CaptureBone(bone);
            model.ControlBone(bone, in turned, false);
            var at = turned;
            (at.M14, at.M24, at.M34) = (place.M14, place.M24, place.M34);
            metal.SetTransform(in at);
            Buttons2EC[ActionMetal + i].Gadget00!.FollowFlashObject();
        }
    }

    // ---- what the player does ----

    /// <summary>vt+0x68 00619470(action) (RET 4; raw): nothing while he is asked something; before the server has sent the ship everything is used up and does nothing, the way out too.</summary>
    public override bool OnAction(int action)
    {
        if (Asked235) return false;
        if (!Known334) return true;
        switch (action)
        {
            case ActionHullTab:
            case ActionInsigniaTab:
            case ActionNameTab:
            case ActionPaintTab:
                Beep();
                Choose(action);
                Way23C = 5;
                Turns237 = true;
                return false;
            case ActionBuy:
                Click();
                Name308?.SetActive(false);
                AskWhetherToBuy();
                return true;
            case ActionCancel:
            case ActionEscape:
                Click();
                Way23C = 0;
                Leaves239 = true;
                Name308?.SetActive(false);
                return true;
            case ActionHullLeft:
            case ActionHullRight:
                Beep();
                Turn(ref Data->Hull, action == ActionHullRight);
                return false;
            case ActionWingLeft:
            case ActionWingRight:
                Beep();
                Turn(ref Data->Wing, action == ActionWingRight);
                return false;
            case ActionFlat:
            case ActionGlossy:
                Beep();
                Paint.Field18 = (byte)(action == ActionFlat ? 1 : 0);
                Choose(action);
                PaintShip();
                SetDecal();
                ShowChosen();
                return false;
            case >= ActionMetal and < ActionMetal + Metals:
                Beep();
                Paint.Field1C = action - ActionMetal;
                PaintShip();
                ShowChosen();
                return false;
            case >= ActionPrimary and <= ActionPaintEngine:
                Beep();
                if (action <= ActionSecondary) Colour310 = action - ActionPrimary;
                else Part30C = action switch { ActionPaintHull => 0, ActionPaintProfession => 1, ActionPaintWing => 2, _ => 3 };
                Choose(action);
                MovePuller();
                ShowChosen();
                return false;
            case ActionName:
                Click();
                if (Name308 is not { } box) return false; // retail does not ask
                HideNameText();
                byte* text = box.CopyText();
                box.SetText(EnbStringEditor.StrLen(text) != 0 ? text : null, false);
                box.SetActive(true);
                EnbRetailHeap.FreeMemory(text);
                return false;
            case >= ActionInsignia and < ActionInsigniaBack:
                Beep();
                Insignia318 = First314 + action - ActionInsignia;
                KeepInsignia();
                ShowInsignia();
                SetDecal();
                return false;
            case ActionInsigniaBack:
                if (First314 != 0) First314--;
                ShowInsignia();
                ShowChosen();
                return false;
            case ActionInsigniaOn:
                if (CanGoOn) First314++;
                ShowInsignia();
                ShowChosen();
                return false;
            case ActionPan:
                Beep();
                Pip2E0?.ResetOffset();
                return false;
            case ActionTurn:
                Beep();
                Pip2E0?.ResetView();
                return false;
            case ActionPalette:
                if (Page2E8 == PagePaint)
                {
                    Paint.Field1C = -1;
                    ShowChosen();
                }
                CountCost();
                return false;
            default:
                return false;
        }
    }

    private static void Beep() => EnbRslSoundSystem.LoadAudioResource("ButtonClick02.wav"u8, 2);

    private static void Click() => EnbRslSoundSystem.LoadAudioResource("Login_Mouse_Click"u8, 2);

    private void Turn(ref int style, bool next)
    {
        if (next) style = style + 1 > 2 ? 0 : style + 1;
        else style = style - 1 < 0 ? 2 : style - 1;
        ShowChosen();
        MakeShip();
    }

    /// <summary>0061E730(event, gadget) (RET 8; raw), on the interface's map with the key 0. (No gadget: reported, 00B76BEC, line 0x7E4.)</summary>
    private void OnFlash(ref EnbFlashingGadgetEvent e)
    {
        if (e.Gadget is not { } gadget)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B76BEC, File, 0x7E4);
            return;
        }
        if (!gadget.Flash20.Present || (gadget.Flags2C & 4) == 0) return;
        for (int i = 1; i < ActionCount; i++)
        {
            if (Buttons2EC[i].Gadget00 != gadget) continue;
            if (i is ActionBuy or ActionCancel or ActionEscape or ActionName or ActionInsigniaBack or ActionInsigniaOn) EnbRslSoundSystem.LoadAudioResource("Login_Mouse_Over_Buttons"u8, 2);
            return;
        }
    }
}

/// <summary>A C text in a span.</summary>
internal static class EnbTextSpans
{
    /// <summary>What stands before its first 0.</summary>
    public static ReadOnlySpan<byte> SliceToEnd(this ReadOnlySpan<byte> text)
    {
        int end = text.IndexOf((byte)0);
        return end < 0 ? text : text[..end];
    }
}
