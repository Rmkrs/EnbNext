using System.Numerics;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The ship of a new character (0x26C bytes, vtable 00AF79A4; ui_shipcust.cpp 00622180..00628A30), a window on <see cref="EnbCharacterView"/> with a model for each of its four pages, FA_SHIP01
/// to FA_SHIP04: the hull and the wings; the paint of the four parts, two colours each, flat or glossy, or a metal; the insignia; the name and its colour. The ship is in the middle, turned by the mouse
/// or the buttons (<see cref="EnbShipPip"/>). What the player makes goes to the view's <see cref="EnbCharacterView.Ship244"/> when he goes on, not when he goes back. Type: base +0x84, +0x26C. <para>A
/// page is changed, and the window is left, in the frame after the click. The functions are single precision, as the client's FPU is. Oddities that are kept: the colours of the ship are put on it three
/// times when the window opens; after the player has gone back and come again a colour's puller stands where the ship has it, but another race's ship begins anew.</para> <para>Left out, for nobody asks
/// for them: the constructor's fourth argument (the view gives 0, 006792EF) and +0x210, +0x212, +0x214, which nobody reads. Not called: 006216D0, 00624D70. The map of the buttons (+0x238, by what
/// each does) is an array here: its numbers are small, and it is walked in the same order.</para></summary>
public sealed unsafe class EnbShipCreationInterface : EnbInterfaceWindow
{
    /// <summary>00B89DEC: ui_shipcust.cpp.</summary>
    private const uint File = 0x00B89DEC;
    /// <summary>The pages (+0x234).</summary>
    public const int PageHull = 0, PagePaint = 1, PageInsignia = 2, PageName = 3;
    /// <summary>What a button does. The ten insignia are 0x1D to 0x26.</summary>
    public const int ActionHullTab = 1, ActionInsigniaTab = 2, ActionNameTab = 3, ActionPaintTab = 4, ActionContinue = 5, ActionBack = 6, ActionHullLeft = 7, ActionHullRight = 8, ActionWingLeft = 9,
        ActionWingRight = 10, ActionRandom = 0xB, ActionTurnUp = 0xC, ActionTurnDown = 0xD, ActionTurnLeft = 0xE, ActionTurnRight = 0xF, ActionFlat = 0x10, ActionGlossy = 0x11, ActionMetal = 0x12,
        ActionPrimary = 0x15, ActionSecondary = 0x16, ActionPaintHull = 0x17, ActionPaintWing = 0x18, ActionPaintProfession = 0x19, ActionPaintEngine = 0x1A, ActionName = 0x1B, ActionQuit = 0x1C,
        ActionInsignia = 0x1D, ActionInsigniaBack = 0x29, ActionInsigniaOn = 0x2A, ActionPanLeft = 0x2B, ActionPanRight = 0x2C, ActionPanUp = 0x2D, ActionPanDown = 0x2E, ActionZoomIn = 0x2F,
        ActionZoomOut = 0x30, ActionPan = 0x31, ActionTurn = 0x32, ActionPalette = 0x33;
    private const int ActionShip = 0x34, ActionNameBox = 0x36, ActionCount = 0x33;
    /// <summary>How many insignia are shown at a time.</summary>
    public const int InsigniaShown = 10;
    private const int Metals = 3;
    /// <summary>00AF794C, 00AF7950, 00AF7954: how fast a button turns, moves and brings nearer.</summary>
    private const float TurnSpeed = 1f, PanSpeed = 1f, ZoomSpeed = 1f;
    /// <summary>00AEFBE0: a text that cannot be used.</summary>
    private const float Dimmed = 0.33f;
    /// <summary>The most characters of a name (00626A7F).</summary>
    public const int MostCharacters = 0x19;

    /// <summary>00B89C60 and 00B89C64, by page.</summary>
    private static readonly string[] s_models = ["FA_SHIP01", "FA_SHIP02", "FA_SHIP03", "FA_SHIP04"];
    private static readonly byte[][] s_layouts = [T("fa_ship01.ini"), T("fa_ship02.ini"), T("fa_ship03.ini"), T("fa_ship04.ini")];
    /// <summary>00B89C80 and 00B89C8C.</summary>
    private static readonly byte[][] s_hullTexts = [T("HULL00_fa_ship01"), T("HULL01_fa_ship01"), T("HULL02_fa_ship01")], s_wingTexts = [T("WING00_fa_ship01"), T("WING01_fa_ship01"), T("WING02_fa_ship01")];
    private static ReadOnlySpan<byte> NameText => "NAME_fa_ship04\0"u8;
    private static ReadOnlySpan<byte> NoneText => "NONE_fa_ship03\0"u8;

    private static byte[] T(string name) => System.Text.Encoding.ASCII.GetBytes(name + "\0");

    /// <summary>What 00625A60 makes a button of: the action, the part of the model, its text or none, the group of which one is chosen, and its key.</summary>
    private readonly record struct Entry(int Action, string Part, byte[]? Text = null, int Group = 0, ushort Key = 0);

    private static readonly Entry[] s_tabs =
    [
        new(ActionHullTab, "HULL_TAB", T("hull_tab_fa_ship")), new(ActionInsigniaTab, "INSIGNIA_TAB", T("insignia_tab_fa_ship")), new(ActionNameTab, "NAME_TAB", T("name_tab_fa_ship")),
        new(ActionPaintTab, "PAINT_TAB", T("paint_tab_fa_ship")),
    ];
    private static readonly Entry[] s_turns =
    [
        new(ActionTurnUp, "TURN_UP"), new(ActionTurnDown, "TURN_DOWN"), new(ActionTurnLeft, "TURN_LEFT"), new(ActionTurnRight, "TURN_RIGHT"), new(ActionPanLeft, "PAN_LEFT"), new(ActionPanRight, "PAN_RIGHT"),
        new(ActionPanUp, "PAN_UP"), new(ActionPanDown, "PAN_DOWN"), new(ActionZoomIn, "ZOOM_IN"), new(ActionZoomOut, "ZOOM_OUT"), new(ActionPan, "PAN"), new(ActionTurn, "TURN"),
    ];
    private static readonly Entry[][] s_pages =
    [
        [
            new(ActionContinue, "CONFIRM", T("confirm_fa_ship01"), 0, 0xD), new(ActionBack, "EXIT", T("exit_fa_ship01")), new(ActionHullLeft, "HULL_LEFT"), new(ActionHullRight, "HULL_RIGHT"),
            new(ActionWingLeft, "WING_LEFT"), new(ActionWingRight, "WING_RIGHT"), new(ActionRandom, "RANDOM", T("RANDOM_fa_ship01")),
        ],
        [
            new(ActionContinue, "CONFIRM", T("confirm_fa_ship02"), 0, 0xD), new(ActionBack, "EXIT", T("exit_fa_ship02")), new(ActionGlossy, "GLOSSY", T("glossy_fa_ship02"), 4),
            new(ActionFlat, "FLAT", T("flat_fa_ship02"), 4), new(ActionRandom, "RANDOM", T("RANDOM_fa_ship02")), new(ActionMetal, "METAL00"), new(ActionMetal + 1, "METAL01"), new(ActionMetal + 2, "METAL02"),
            new(ActionPrimary, "PRIMARY", T("primary_fa_ship02"), 3), new(ActionSecondary, "SECONDARY", T("secondary_fa_ship02"), 3), new(ActionPaintHull, "HULL", T("hull_fa_ship02"), 1),
            new(ActionPaintWing, "WING", T("wing_fa_ship02"), 1), new(ActionPaintProfession, "PROFESSION", T("profession_fa_ship02"), 1), new(ActionPaintEngine, "ENGINE", T("engine_fa_ship02"), 1),
        ],
        [
            new(ActionContinue, "CONFIRM", T("confirm_fa_ship03"), 0, 0xD), new(ActionBack, "EXIT", T("exit_fa_ship03")), new(ActionRandom, "RANDOM", T("RANDOM_fa_ship03")), new(ActionInsigniaBack, "LEFT"),
            new(ActionInsigniaOn, "RIGHT"),
        ],
        [
            new(ActionContinue, "CONFIRM", T("confirm_fa_ship04"), 0, 0xD), new(ActionBack, "EXIT", T("exit_fa_ship04")), new(ActionRandom, "RANDOM", T("RANDOM_fa_ship04")), new(ActionName, "NAME", T("NAME_fa_ship04")),
        ],
    ];
    private static readonly Entry[] s_places =
    [
        new(ActionInsignia, "D00", T("NONE_fa_ship03"), 2), new(ActionInsignia + 1, "D01", null, 2), new(ActionInsignia + 2, "D02", null, 2), new(ActionInsignia + 3, "D03", null, 2),
        new(ActionInsignia + 4, "D04", null, 2), new(ActionInsignia + 5, "D05", null, 2), new(ActionInsignia + 6, "D06", null, 2), new(ActionInsignia + 7, "D07", null, 2), new(ActionInsignia + 8, "D08", null, 2),
        new(ActionInsignia + 9, "D09", null, 2),
    ];
    private static readonly string[] s_insignia = ["D00", "D01", "D02", "D03", "D04", "D05", "D06", "D07", "D08", "D09"];

    private static readonly EnbSignalHandler<EnbFlashingGadgetEvent> s_onFlash =
        static (object target, ref EnbFlashingGadgetEvent e, nuint key, object? sender) => ((EnbShipCreationInterface)target).OnFlash(ref e);

    /// <summary>A button of the page (a node of the map +0x238, from its +0x10).</summary>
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

    /// <summary>+0x84.</summary>
    public readonly EnbShipModel Ship84;
    /// <summary>+0x208.</summary>
    public readonly EnbCharacterView View208;
    /// <summary>+0x20C.</summary>
    public readonly IEnbLooksTask Task20C;
    /// <summary>+0x211: the player is asked something.</summary>
    public bool Asked211;
    /// <summary>+0x213: another page, +0x215: the window is left, in the next frame; +0x218 5 on, 0 back.</summary>
    public bool Turns213, Leaves215;
    public int Way218;
    /// <summary>+0x21C: "BLACK.TGA", what stands where no insignia is; counted.</summary>
    public EnbTextureClass? Black21C;
    /// <summary>+0x220, +0x224, +0x228: the metals, on the page of the paint; not counted.</summary>
    public readonly EnbRenderObjClass?[] Metals220 = new EnbRenderObjClass?[Metals];
    /// <summary>+0x22C: the ship.</summary>
    public EnbShipPip? Pip22C;
    /// <summary>+0x234: the page.</summary>
    public int Page234 = PageHull;
    /// <summary>+0x238: the buttons of the page, by what they do.</summary>
    public readonly Button[] Buttons238 = new Button[ActionCount];
    /// <summary>+0x248: the page's texts and layout are there.</summary>
    public bool Loaded248;
    /// <summary>+0x24C: the palette, on the pages of the paint and of the name.</summary>
    public EnbLooksField Palette24C = EnbLooksField.Empty;
    /// <summary>+0x250: its picture; counted.</summary>
    public EnbTextureClass? Picture250;
    /// <summary>+0x254: the box of the name; the window's list owns it.</summary>
    public EnbTextGadget? Name254;
    /// <summary>+0x258: the part whose paint is changed: 0 the hull, 1 that of the profession, 2 the wings, 3 the engines; +0x25C its second colour.</summary>
    public int Part258, Colour25C;
    /// <summary>+0x260: the first insignia that is shown; +0x264 the chosen one: 0 none, the others from 1.</summary>
    public int First260, Insignia264;
    /// <summary>+0x268.</summary>
    public EnbDecalDefinitionManager? Decals268;

    private EnbRenderObjClass? Model => View208.Models1B8[0];
    private EnbShipData* Data => Ship84.Data;
    private ref EnbShipPaint Paint => ref Data->Parts[Part258 * 2 + Colour25C];

    /// <summary>ShipCreationControllerCtor 00622180(view, layer, <paramref name="fromTheName"/>, 0) (RET 0x10; raw): the ship the view has; its race and profession those of the character, with their hull,
    /// wings and colours, unless the player comes back from the page of the name (mode 5).</summary>
    public EnbShipCreationInterface(EnbCharacterView view, IEnbSceneClass? scene, IEnbLooksTask task, bool fromTheName) : base(view, scene, 0x26C)
    {
        View208 = view;
        Task20C = task;
        Ship84 = new EnbShipModel();
        *Ship84.Data = *view.Ship244;
        var sort = new EnbLocalInterfaceSort(this);
        try
        {
            Make(fromTheName);
            EnbSignalMap.Interface.Connect(0, this, s_onFlash);
        }
        finally
        {
            sort.Close();
        }
    }

    private void Make(bool fromTheName)
    {
        var view = View208;
        if (!fromTheName)
        {
            Data->SetRace(view.Looks88.ReadInt32(0x10));
            Data->ResetPaints();
            Data->SetProfession(view.Looks88.ReadInt32(0x14));
            view.StopSpeech();
            Narrate("ShipCreationGeometry\0"u8, "1492_00_300se.mp3\0"u8, "1492_00_301se.mp3\0"u8, "1492_00_302se.mp3\0"u8, "1492_00_303se.mp3\0"u8);
        }
        var assets = EnbW3DAssetManager.Instance!;
        var mirror = view.Reflections3A4;
        mirror?.BuildReflectionTextures(assets.Dx8!, assets, 100005, 1);
        Insignia264 = Data->Field44 == EnbShipModel.NoDecal ? 0 : Data->Field44 + 1;
        var pip = Pip22C = new EnbShipPip(EnbShipPip.Ship);
        pip.Init(view);
        pip.SetLights(0);
        pip.SetSortFrom(1, null);
        pip.Place(new Vector2(640f, 480f), Vector2.Zero, 0x1C);
        Gadgets64.Add(pip, ActionShip, View48);
        view.SetNarratorAway(true);
        Decals268 = new EnbDecalDefinitionManager(assets, EnbGameFiles.Factory);
        AddKey(0x1B, ActionQuit);
        Ship84.Build(mirror, Insignia264, Decals268);
        ShowShip();
        ShowPage(Page234);
        Ship84.Paint(mirror);
        Ship84.SetDecal(Insignia264, Decals268);
        Ship84.SetName();
        EnbWW3D.MeshRenderer!.Invalidate();
    }

    private void AddKey(ushort key, int action)
    {
        var e = new EnbInputEvent { Key = key };
        Keys4C.Add(in e, action);
    }

    // 00622796, 0062726D and wherever the ship was made anew (its vt+0x7C or, with one there, vt+0x84).
    private void ShowShip()
    {
        if (Pip22C is not { } pip || Ship84.Hull160 is not { } hull) return; // retail does not ask
        if (pip.Object54 is null) pip.SetObject(hull);
        else pip.Exchange(hull);
    }

    /// <summary>vt+0 00622A30 -> 00622B90 (raw).</summary>
    protected override void Destruct()
    {
        CloseBase();
        if (Pip22C is { } pip)
        {
            pip.TakeOut();
            pip.Clear();
            Gadgets64.Remove(pip);
            Pip22C = null;
        }
        if (Name254 is not null) Gadgets64.Remove(Name254);
        Name254 = null;
        DropButtons();
        DropTexts();
        Let(ref Picture250);
        Palette24C.Release();
        Let(ref Black21C);
        Decals268?.Destroy();
        Decals268 = null;
        View208.DropModel(0);
        EnbSignalMap.Interface.Disconnect(0, this, s_onFlash);
        Ship84.Release();
        base.Destruct();
    }

    private static void Let(ref EnbTextureClass? texture)
    {
        texture?.ReleaseRef();
        texture = null;
    }

    private void DropButtons()
    {
        foreach (ref var button in Buttons238.AsSpan())
        {
            if (button.Gadget00 is not null) Gadgets64.Remove(button.Gadget00);
            button = default;
        }
    }

    private void DropTexts()
    {
        if (!Loaded248) return;
        EnbAttachedTexts.Instance!.Remove(Model);
        EnbInterfaceLayoutMap.Instance!.Release(EnbGameFiles.Factory, s_layouts[Page234]);
        Loaded248 = false;
    }

    // ---- the pages ----

    /// <summary>00625A60(page) (RET 4; raw): the window closes, what belonged to the page before goes, the other model comes with its texts and buttons, and it opens again.</summary>
    private void ShowPage(int page)
    {
        var sort = new EnbLocalInterfaceSort(this);
        var layer = new EnbRenderLayer();
        layer.SetScene(Scene44);
        layer.SetCamera(View208.GetUiCamera());
        try
        {
            CloseBase();
            DropButtons();
            DropTexts();
            if (Page234 == PagePaint) Metals220.AsSpan().Clear();
            else if (Page234 == PageInsignia) Let(ref Black21C);
            else if (Page234 == PageName)
            {
                if (Name254 is not null) Gadgets64.Remove(Name254);
                Name254 = null;
            }
            if (Palette24C.Gadget00 is not null) Gadgets64.Remove(Palette24C.Gadget00);
            Palette24C.Release();
            View208.DropModel(0);
            View208.SetModel(0, s_models[page]);
            EnbInterfaceLayoutMap.Instance!.Load(EnbGameFiles.Factory, s_layouts[page]);
            // Not as in retail, which goes on without the model and ends.
            if (Model is { } model)
            {
                EnbAttachedTexts.Instance!.Add(model);
                Page234 = page;
                Loaded248 = true;
                MakeButtons(model, in layer, s_tabs);
                MakeButtons(model, in layer, s_pages[page]);
                MakeButtons(model, in layer, s_turns);
                MakePage(model, in layer);
            }
            OpenBase();
            EnbWW3D.MeshRenderer!.Invalidate();
        }
        finally
        {
            layer.Release();
            sort.Close();
        }
    }

    private void MakePage(EnbRenderObjClass model, in EnbRenderLayer layer)
    {
        var view = View208;
        switch (Page234)
        {
            case PageHull:
                Choose(ActionHullTab);
                ShowChosen();
                break;
            case PagePaint:
                for (int i = 0; i < Metals; i++) Metals220[i] = Buttons238[ActionMetal + i].Gadget00?.Object30;
                Choose(ActionPaintTab);
                MakePalette(model, "fa_ship_color.tga", in layer);
                ShowChosen();
                view.StopSpeech();
                Narrate("ShipCreationColor\0"u8, "1492_00_306se.mp3\0"u8, "1492_00_307se.mp3\0"u8, "1492_00_308se.mp3\0"u8, default);
                break;
            case PageInsignia:
                Choose(ActionInsigniaTab);
                MakeButtons(model, in layer, s_places);
                var black = EnbW3DAssetManager.Instance!.GetTexture("BLACK.TGA", 0, 0, true);
                Black21C?.ReleaseRef();
                Black21C = black;
                int last = Decals268!.TextureCount - (InsigniaShown - 1);
                First260 = Insignia264 < 0 ? 0 : last < Insignia264 ? last : Insignia264;
                ShowInsignia();
                ShowChosen();
                view.StopSpeech();
                Narrate("ShipCreationDecal\0"u8, "1492_00_311se.mp3\0"u8, default, default, default);
                break;
            case PageName:
                Choose(ActionNameTab);
                var box = Name254 = new EnbTextGadget(this, MostCharacters, NameText, model, EnbTextGadget.Scrolls | 0x2C0, null); // 00B08CB8 | 00B08CC4
                box.Left78 = 10f;
                box.SetView(in layer);
                if (Data->Name[0] != 0)
                {
                    HideNameText();
                    box.SetText(Data->Name, false);
                }
                Gadgets64.Add(box, ActionNameBox, View48);
                MakePalette(model, "fa_name_color.tga", in layer);
                view.StopSpeech();
                Narrate("ShipCreationName\0"u8, "1492_00_312se.mp3\0"u8, default, default, default);
                break;
        }
    }

    /// <summary>00624B50(action, part, text, key, group) (RET 0x14; raw).</summary>
    private void MakeButtons(EnbRenderObjClass model, in EnbRenderLayer layer, Entry[] entries)
    {
        foreach (var entry in entries)
        {
            if (model.GetSubObjectByName(entry.Part) is not { } part) continue; // retail does not ask
            EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(part, false);
            var gadget = new EnbUiButtonGadget(part, in layer, 0x55, EnbButtonGadget.DimsHeld | EnbButtonGadget.DimsOff);
            Buttons238[entry.Action] = new Button { Gadget00 = gadget, Text0C = entry.Text, Group12 = entry.Group };
            Gadgets64.Add(gadget, entry.Action, View48);
            if (entry.Key != 0) AddKey(entry.Key, entry.Action);
            part.ReleaseRef();
        }
    }

    // The text on the box: seen until there is a name.
    private void HideNameText()
    {
        var text = EnbAttachedTexts.Instance!.Get(NameText, Model);
        if (!text.IsHidden()) text.SetHidden(true);
    }

    /// <summary>006249D0(on) (RET 4; raw): every button with its text, the palette and the ship can be used, or not.</summary>
    private void SetReady(bool on)
    {
        foreach (ref readonly var button in Buttons238.AsSpan())
        {
            if (button.Gadget00 is not { } gadget) continue;
            gadget.SetEnabled(on);
            if (button.Text0C is null) continue;
            var text = EnbAttachedTexts.Instance!.Get(button.Text0C, Model);
            text.Field2FC = on ? 1f : Dimmed;
            text.Byte4C5 = 0;
        }
        Palette24C.Gadget00?.SetEnabled(on);
        Pip22C?.SetEnabled(on);
    }

    /// <summary>006257A0(action) (RET 4), written out in many places, with 006259C0(group): this one is the chosen one of its group and flashes, no other of the group does.</summary>
    private void Choose(int action)
    {
        ref var chosen = ref Buttons238[action];
        if (chosen.Gadget00 is not { } gadget) return; // retail makes an entry without a gadget and ends
        ChooseNone(chosen.Group12);
        gadget.Flags2C |= 0x800;
        gadget.StartFlash(false, null);
        chosen.Chosen14 = true;
    }

    private void ChooseNone(int group)
    {
        foreach (ref var button in Buttons238.AsSpan())
        {
            if (button.Gadget00 is not { } gadget || button.Group12 != group) continue;
            gadget.Flags2C &= ~0x800u;
            gadget.StopFlash();
            button.Chosen14 = false;
        }
    }

    /// <summary>006277A0 (raw): what is chosen on the page: the name of the hull and of the wings; the part, its colour and whether it is flat or glossy (with a metal neither can be chosen, and the
    /// puller is away); the arrows of the insignia. The page's tab last.</summary>
    private void ShowChosen()
    {
        switch (Page234)
        {
            case PageHull:
                ShowOne(s_hullTexts, Data->Hull);
                ShowOne(s_wingTexts, Data->Wing);
                Choose(ActionHullTab);
                break;
            case PagePaint:
                Choose(Colour25C == 0 ? ActionPrimary : ActionSecondary);
                Choose(Paint.Field18 == 0 ? ActionGlossy : ActionFlat);
                if ((uint)Part258 < 4) Choose(Part258 switch { 0 => ActionPaintHull, 1 => ActionPaintProfession, 2 => ActionPaintWing, _ => ActionPaintEngine });
                bool painted = Paint.Field1C == -1;
                Palette24C.Puller04?.SetHidden(!painted);
                Buttons238[ActionGlossy].Gadget00?.SetEnabled(painted);
                Buttons238[ActionFlat].Gadget00?.SetEnabled(painted);
                Choose(ActionPaintTab);
                break;
            case PageInsignia:
                Enable(ActionInsigniaOn, (uint)First260 < unchecked((uint)(Decals268!.TextureCount - (InsigniaShown - 1))));
                Enable(ActionInsigniaBack, First260 != 0);
                Choose(ActionInsigniaTab);
                break;
            case PageName:
                Choose(ActionNameTab);
                break;
        }

        void ShowOne(byte[][] names, int which)
        {
            for (int i = 0; i < names.Length; i++)
            {
                var text = EnbAttachedTexts.Instance!.Get(names[i], Model);
                if (text.IsHidden() != (i != which)) text.SetHidden(i != which);
            }
        }

        void Enable(int action, bool on)
        {
            if (Buttons238[action].Gadget00 is { } gadget && gadget.IsEnabled() != on) gadget.SetEnabled(on);
        }
    }

    /// <summary>006280E0 (raw): ten insignia from <see cref="First260"/> on; the chosen one flashes. The first of all is none: black, with its text.</summary>
    private void ShowInsignia()
    {
        if (Model is not { } model) return;
        ChooseNone(2);
        var none = EnbAttachedTexts.Instance!.Get(NoneText, model);
        if (!none.IsHidden()) none.SetHidden(true);
        for (int i = 0; i < InsigniaShown; i++)
        {
            if (model.GetSubObjectByName(s_insignia[i]) is not { } part) continue;
            int number = First260 + i;
            if (number == 0)
            {
                if (none.IsHidden()) none.SetHidden(false);
                EnbClientAvatarObject.ReplaceMaterialTexture(part, Black21C, 0);
            }
            else
            {
                var texture = Decals268!.GetTexture(number - 1);
                EnbClientAvatarObject.ReplaceMaterialTexture(part, texture, 0);
                if (number == Insignia264) Choose(ActionInsignia + i);
                texture?.ReleaseRef();
            }
            part.ReleaseRef();
        }
    }

    // ---- the palette ----

    /// <summary>00625440 (raw): the palette of the page with its puller, where the colour lies. A picture that is missing is asserted ("ColorSliderTexture" 00B896EC, line 0x640).</summary>
    private void MakePalette(EnbRenderObjClass model, string picture, in EnbRenderLayer layer)
    {
        Palette24C = EnbLooksField.Empty;
        if (model.GetSubObjectByName("COLOR_PALETTE") is not { } part) return; // retail does not ask
        EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(part, false);
        var texture = EnbW3DAssetManager.Instance!.GetTexture(picture, 0, 0, true);
        Picture250?.ReleaseRef();
        Picture250 = texture;
        if (texture is null) EnbRetailReport.ReportAssertionFailure(0x00B896EC, File, 0x640);
        EnbClientAvatarObject.ReplaceMaterialTexture(part, texture, 0);
        Palette24C.Gadget00 = new EnbMovingButtonGadget(part, null, in layer, 0, 0, 0);
        Palette24C.Gadget00.Flags2C |= 0x400;
        Palette24C.MoveToGadget();
        part.ReleaseRef();
        Palette24C.Puller04 = model.GetSubObjectByName("PULL_COLOR");
        EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(Palette24C.Puller04, true);
        Gadgets64.Add(Palette24C.Gadget00, ActionPalette, View48, true, true);
        MovePuller();
    }

    // 006251F0 and 00627730: the colour and its place: of the part, or on the page of the name that of the name.
    private void SetColour(Vector3 colour, Vector2 at)
    {
        if (Page234 == PagePaint)
        {
            ref var paint = ref Paint;
            (paint.Colour[0], paint.Colour[1], paint.Colour[2]) = (colour.X, colour.Y, colour.Z);
            (paint.U, paint.V) = (at.X, at.Y);
            return;
        }
        (Data->NameColour[0], Data->NameColour[1], Data->NameColour[2]) = (colour.X, colour.Y, colour.Z);
        (Data->NameU, Data->NameV) = (at.X, at.Y);
    }

    /// <summary>00625260 (raw).</summary>
    private void MovePuller() => Palette24C.PutAt(Model, Page234 == PagePaint ? new Vector2(Paint.U, Paint.V) : new Vector2(Data->NameU, Data->NameV));

    private Vector3 ColourAt(Vector2 at) => EnbLooksPicture.GetColour(((EnbMovingButtonGadget)Palette24C.Gadget00!).Object30!, at.X, 1f - at.Y);

    /// <summary>00624E50 (raw), once a frame: the colour under the puller, while the player drags it.</summary>
    private void StepPalette()
    {
        if (Page234 is not (PagePaint or PageName)) return;
        if (Palette24C.Drag(Model, out var at))
        {
            SetColour(ColourAt(at), at);
            if (Page234 == PagePaint) Ship84.Paint(View208.Reflections3A4);
            else Ship84.SetName();
        }
        (Palette24C.Gadget00 as EnbMovingButtonGadget)?.Forget();
    }

    // ---- the frame ----

    /// <summary>vt+0x60 00622FC0 (raw): a name that was typed is on the ship in the same frame.</summary>
    public override void Step()
    {
        if (Name254 is { } box)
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
                Ship84.SetName();
                box.Changed38 = true;
            }
            box.Update();
        }
        StepScreen();
        if (Pip22C is null) return; // the window went with the screen
        Pip22C.Step();
        StepMetals();
        StepPalette();
    }

    /// <summary>00624270 (raw): the buttons that are held; then the page or the way out that was chosen, and the question whether to leave.</summary>
    private void StepScreen()
    {
        if (Pip22C is { } pip)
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
        if (Turns213)
        {
            Turns213 = false;
            for (int i = ActionHullTab; i <= ActionPaintTab; i++)
            {
                if (!Buttons238[i].Chosen14) continue;
                ShowPage(i switch { ActionHullTab => PageHull, ActionInsigniaTab => PageInsignia, ActionNameTab => PageName, _ => PagePaint });
                return;
            }
            EnbRetailReport.ReportAssertionFailure(0x00B6E944, File, 0x4C7);
        }
        if (Leaves215)
        {
            if (Way218 == 5)
            {
                Data->Field44 = Insignia264 == 0 ? EnbShipModel.NoDecal : Insignia264 - 1;
                *View208.Ship244 = *Data; // 0055D8A0
                Task20C.GoNext();
            }
            else Task20C.GoBack();
            if (Pip22C is null) return;
        }
        if (View208.StepQuitQuestion())
        {
            SetReady(true);
            ShowChosen();
        }
        bool asked = (View208.Object34 as IEnbViewQuestion)?.Open7C ?? false;
        if (asked == Asked211) return;
        Asked211 = asked;
        SetReady(!asked);
        if (!asked) ShowChosen();

        bool Held(int action) => Buttons238[action].Gadget00 is { } gadget && (EnbGadget.StickyLeft == gadget || EnbGadget.StickyRight == gadget);
    }

    /// <summary>00628420 (raw): the three metals turn, the chosen one faster: 2 against 0.3 in a second.</summary>
    private void StepMetals()
    {
        if (Metals220[0] is null && Metals220[1] is null && Metals220[2] is null) return;
        var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
        float time = EnbX87.MulU32(dx8.TextureClock - dx8.PreviousTextureClock, 0.001f);
        float slow = time * 0.3f, fast = time + time;
        for (int i = 0; i < Metals; i++)
        {
            if (Metals220[i] is not { } metal) continue;
            metal.ValidateTransform();
            var at = metal.Transform;
            EnbMatrix3D.ApplyRotationC(ref at, Paint.Field1C == i ? fast : slow);
            metal.SetTransform(in at);
            Buttons238[ActionMetal + i].Gadget00!.FollowFlashObject();
        }
    }

    /// <summary>vt+0x78 006288C0 (RET 4): the answer of the server (6 at +0xC, 0x11 at +0x10 is a bad name, of which retail writes a line for its own developers) is this window's.</summary>
    public override unsafe bool Slot78(Packets.EnbGlobalErrorPacket* packet) => true;

    // ---- what the player does ----

    /// <summary>vt+0x68 00623080(action) (RET 4; raw): nothing while he is asked something. Only the ways out say that it is used up.</summary>
    public override bool OnAction(int action)
    {
        if (Asked211) return false;
        var mirror = View208.Reflections3A4;
        switch (action)
        {
            case ActionHullTab:
            case ActionInsigniaTab:
            case ActionNameTab:
            case ActionPaintTab:
                Beep();
                Choose(action);
                Way218 = 5;
                Turns213 = true;
                View208.StopSpeech();
                return false;
            case ActionContinue:
            case ActionBack:
                Click();
                Way218 = action == ActionContinue ? 5 : 0;
                Leaves215 = true;
                Name254?.SetActive(false);
                View208.StopSpeech();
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
            case ActionRandom:
                Beep();
                TakeChance();
                return false;
            case ActionFlat:
            case ActionGlossy:
                Beep();
                Paint.Field18 = (byte)(action == ActionFlat ? 1 : 0);
                Choose(action);
                Ship84.Paint(mirror);
                Ship84.SetDecal(Insignia264, Decals268);
                ShowChosen();
                return false;
            case >= ActionMetal and < ActionMetal + Metals:
                Beep();
                Paint.Field1C = action - ActionMetal;
                Ship84.Paint(mirror);
                ShowChosen();
                return false;
            case >= ActionPrimary and <= ActionPaintEngine:
                Beep();
                if (action <= ActionSecondary) Colour25C = action - ActionPrimary;
                else Part258 = action switch { ActionPaintHull => 0, ActionPaintProfession => 1, ActionPaintWing => 2, _ => 3 };
                Choose(action);
                MovePuller();
                ShowChosen();
                return false;
            case ActionName:
                Click();
                if (Name254 is not { } box) return false; // retail does not ask
                HideNameText();
                byte* text = box.CopyText();
                box.SetText(EnbStringEditor.StrLen(text) != 0 ? text : null, false);
                box.SetActive(true);
                EnbRetailHeap.FreeMemory(text);
                return false;
            case ActionQuit:
                Click();
                View208.AskToQuit();
                View208.StopSpeech();
                return true;
            case >= ActionInsignia and < ActionInsigniaBack:
                Beep();
                Insignia264 = First260 + action - ActionInsignia;
                ShowInsignia();
                Ship84.SetDecal(Insignia264, Decals268);
                return false;
            case ActionInsigniaBack:
                if (First260 != 0) First260--;
                ShowInsignia();
                ShowChosen();
                return false;
            case ActionInsigniaOn:
                if ((uint)First260 < unchecked((uint)(Decals268!.TextureCount - (InsigniaShown - 1)))) First260++;
                ShowInsignia();
                ShowChosen();
                return false;
            case ActionPan:
                Beep();
                Pip22C?.ResetOffset();
                return false;
            case ActionTurn:
                Beep();
                Pip22C?.ResetView();
                return false;
            case ActionPalette:
                if (Page234 != PagePaint) return false;
                Paint.Field1C = -1;
                ShowChosen();
                return false;
            default:
                return false;
        }
    }

    private static void Beep() => EnbRslSoundSystem.LoadAudioResource("ButtonClick02.wav"u8, 2);

    private static void Click() => EnbRslSoundSystem.LoadAudioResource("Login_Mouse_Click"u8, 2);

    // One of three; the ship is made anew.
    private void Turn(ref int style, bool next)
    {
        if (next) style = style + 1 > 2 ? 0 : style + 1;
        else style = style - 1 < 0 ? 2 : style - 1;
        ShowChosen();
        MakeShip();
    }

    private void MakeShip()
    {
        Ship84.Build(View208.Reflections3A4, Insignia264, Decals268);
        ShowShip();
    }

    /// <summary>00627200 (raw): chance: hull and wings; for each of the two colours one that all four parts get, or a metal; an insignia; the colour of the name.</summary>
    private void TakeChance()
    {
        ref var random = ref EnbGameRandom.Bdbb84;
        switch (Page234)
        {
            case PageHull:
                Data->Hull = random.Pick(0, 2);
                Data->Wing = random.Pick(0, 2);
                MakeShip();
                break;
            case PagePaint:
                var (part, colour) = (Part258, Colour25C);
                for (Colour25C = 0; Colour25C < 2; Colour25C++)
                {
                    bool metal = random.Pick(0, 1) != 0;
                    bool gloss = random.Pick(0, 1) != 0;
                    int which = random.Pick(0, 2);
                    var at = default(Vector2);
                    var paint = default(Vector3);
                    if (!metal)
                    {
                        at = AnyPlace(ref random);
                        paint = ColourAt(at);
                    }
                    for (Part258 = 0; Part258 < EnbShipData.PartCount; Part258++)
                    {
                        if (metal)
                        {
                            Paint.Field1C = which;
                            continue;
                        }
                        SetColour(paint, at);
                        Paint.Field1C = -1;
                        Paint.Field18 = (byte)(gloss ? 1 : 0);
                    }
                }
                (Part258, Colour25C) = (part, colour);
                Ship84.Paint(View208.Reflections3A4);
                MovePuller();
                break;
            case PageInsignia:
                int count = Decals268!.TextureCount;
                Insignia264 = random.Pick(1, count);
                First260 = Insignia264 < count - InsigniaShown ? Insignia264 : count - InsigniaShown;
                ShowInsignia();
                Ship84.SetDecal(Insignia264, Decals268);
                break;
            case PageName:
                var place = AnyPlace(ref random);
                SetColour(ColourAt(place), place);
                MovePuller();
                Ship84.SetName();
                break;
        }
        ShowChosen();

        // 0 to 1 in hundredths.
        static Vector2 AnyPlace(ref EnbRandomClass random)
        {
            float x = random.Pick(0, 100) * 0.01f;
            return new Vector2(x, random.Pick(0, 100) * 0.01f);
        }
    }

    private void Narrate(ReadOnlySpan<byte> cue, ReadOnlySpan<byte> first, ReadOnlySpan<byte> second, ReadOnlySpan<byte> third, ReadOnlySpan<byte> fourth)
    {
        var tutorial = EnbTutorialManager.Current!;
        if (tutorial.HasBeenPlayed(cue)) return;
        View208.Say(first);
        View208.Say(second);
        View208.Say(third);
        View208.Say(fourth);
        tutorial.MarkPlayed(cue);
    }

    /// <summary>00628900(event, gadget) (RET 8; raw), on the interface's map with the key 0: a sound when the mouse comes onto the ways out, the chance, the name or the arrows of the insignia. (No gadget:
    /// reported, 00B76BEC, line 0x9E6.)</summary>
    private void OnFlash(ref EnbFlashingGadgetEvent e)
    {
        if (e.Gadget is not { } gadget)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B76BEC, File, 0x9E6);
            return;
        }
        if (!gadget.Flash20.Present || (gadget.Flags2C & 4) == 0) return;
        for (int i = 1; i < ActionCount; i++)
        {
            if (Buttons238[i].Gadget00 != gadget) continue;
            if (i is ActionContinue or ActionBack or ActionQuit or ActionName or ActionInsigniaBack or ActionInsigniaOn or ActionRandom)
                EnbRslSoundSystem.LoadAudioResource("Login_Mouse_Over_Buttons"u8, 2);
            return;
        }
    }
}
