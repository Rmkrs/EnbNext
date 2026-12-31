using System.Numerics;
using System.Runtime.InteropServices;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The window of a station in which the looks of the player are bought (0x3D0 bytes, vtable 00AEF6AC; ui_avatar_cust.cpp 0054B7B0..00551C80), the model BUY_AVATAR00: the person in the middle, turned by the mouse or the
/// buttons (<see cref="EnbShipPip"/>), and two pages: the head with hair, beard, tattoo, goggles, ears, three colours and the tattoo's place; the body with its clothes, four colours and a metal each. The server sends what each
/// change costs (<see cref="Start"/>); until then nothing can be done. What the changes cost together and what the player has stands there; he is asked before the looks are sent, or told that there is nothing to buy or that he
/// has too little. Type: base +0xAC, +0x3D0. <para>A near copy of <see cref="EnbAvatarCustomiseInterface"/>, in retail too; the head's shape, the face, man or woman and the size of the body cannot be bought. After a question all
/// buttons are switched on, those of the page that is not shown too: they are hidden, and nothing hits them.</para> <para>Left out: the field +0x2FC, which nothing makes; +0x360 and +0x362 to +0x365, which would stop the buttons
/// too and are never set; the chance in 0054F6F0 (its second argument, always 0: raw 0054DFE0, 00550550). Not called: 0054D720, 0054E610, 0054EAD0, 0054EE40, 0054EE80, 00551300, 005513E0, 00551C80.</para></summary>
public sealed unsafe class EnbAvatarPurchaseInterface : EnbMeshWindow, IEnbServerAvatarLooks
{
    /// <summary>00B7AB88: ui_avatar_cust.cpp; 00BB0A68: recustomization_cost.cpp.</summary>
    private const uint File = 0x00B7AB88, CostFile = 0x00BB0A68;
    /// <summary>The pages (+0xB0); 3 before the first.</summary>
    public const int PageHead = 1, PageBody = 2;
    /// <summary>What a button does. The arrows of the head are 0x10 to 0x19, its colours 0x1A to 0x1C; the arrows of the body 0x20 to 0x23, its colours 0x24 to 0x27.</summary>
    public const int ActionHead = 1, ActionBody = 2, ActionTurn = 3, ActionPan = 8, ActionBuy = 0xD, ActionCancel = 0xE, ActionHair = 0x10, ActionBeard = 0x12, ActionTattoo = 0x14, ActionGoggles = 0x16,
        ActionEars = 0x18, ActionHairColour = 0x1A, ActionEyeColour = 0x1B, ActionSkinColour = 0x1C, ActionShirt = 0x20, ActionTrousers = 0x22, ActionBodyColour = 0x24, ActionMetal = 0x28;
    private const int ActionPerson = 0x2C, ActionHeadField = 0x2E, ActionColourField = 0x2F;
    // The places of some buttons in Buttons1CC.
    private const int TurnLeft = 3, TurnRight = 4, ZoomIn = 5, ZoomOut = 6, PanUp = 8, PanDown = 9, PanLeft = 10, PanRight = 11, Review = 12, Cancel = 13;
    // ... in Head204 and Body240.
    private const int BeardLeft = 2, BeardRight = 3, HeadColours = 10, ScaleIn = 13, ScaleOut = 14, BodyColours = 4, Metals = 8;
    /// <summary>00AEF670, 00AEF674, 00AEF678: how fast a button turns, moves and brings nearer.</summary>
    private const float TurnSpeed = 2f, PanSpeed = 0.75f, ZoomSpeed = 1f;
    /// <summary>The number of the action "a window for looks is open" (0x4E).</summary>
    private const int StationAction = 10;
    private const string SkinPalette = "fa_skin_color.tga", Palette = "fa_avatar_color.tga";

    private static ReadOnlySpan<byte> LayoutFile => "fa_buy_avatar00.ini\0"u8;
    private static ReadOnlySpan<byte> AskToBuy => "AVATAR_CONFIRMATION\0"u8;
    private static ReadOnlySpan<byte> NeedFunds => "NEED_FUNDS\0"u8;
    private static ReadOnlySpan<byte> NoChanges => "NO_CHANGES\0"u8;
    private static readonly byte* s_money = EnbInternedText.Intern("Money"u8);

    /// <summary>00B7A324.</summary>
    private static readonly string[] s_buttons = ["head_tab", "body_tab", "turn", "turn_left", "turn_right", "zoom_in", "zoom_out", "pan", "pan_up", "pan_down", "pan_left", "pan_right", "review_change", "cancel"];
    /// <summary>00B7A394, and the text beside each.</summary>
    private static readonly string[] s_head = ["hair_left", "hair_right", "beard_left", "beard_right", "tattoo_left", "tattoo_right", "eye_left", "eye_right", "ear_left", "ear_right", "hair_color", "p_eye_color", "p_skin_color",
        "scale_in", "scale_out"];
    private static readonly byte[]?[] s_headTexts = [T("style_buy_avatar00"), T("hair_title_buy_avatar00"), T("beard_buy_avatar00"), null, T("details_buy_avatar00"), T("details_buy_avatar00"), T("glasses_buy_avatar00"),
        T("glasses_buy_avatar00"), T("ear_buy_avatar00"), T("ear_buy_avatar00"), T("hair_color_buy_avatar00"), T("eye_color_buy_avatar00"), T("skin_color_buy_avatar00"), null, T("acc_title_buy_avatar00")];
    /// <summary>00B7A40C.</summary>
    private static readonly string[] s_body = ["shirt_style_lef", "shirt_style_rig", "pant_style_left", "pant_style_righ", "p_shirt_color", "s_shirt_color", "p_pant_color", "s_pant_color", "metal00", "metal01", "metal02"];
    private static readonly byte[]?[] s_bodyTexts = [T("shirt_style_buy_avatar00"), null, T("pant_style_buy_avatar00"), T("cloth_title_buy_avatar00"), T("p_shirt_color_buy_avatar00"), T("s_shirt_color_buy_avatar00"),
        T("p_pant_color_buy_avatar00"), T("s_pant_color_buy_avatar00"), T("metals_buy_avatar00"), null, null];
    /// <summary>00B7A464 and 00B7A46C: how the names of a person's parts begin.</summary>
    private static readonly string[] s_genders = ["AM", "AF"], s_races = ["T", "J", "P"];

    private static byte[] T(string name) => System.Text.Encoding.ASCII.GetBytes(name + "\0");

    private static readonly EnbSignalHandler<EnbFlashingGadgetEvent> s_onFlash =
        static (object target, ref EnbFlashingGadgetEvent e, nuint key, object? sender) => ((EnbAvatarPurchaseInterface)target).OnFlash(ref e);

    /// <summary>+0xB0.</summary>
    public int PageB0 = 3;
    /// <summary>+0xB4.</summary>
    public readonly IEnbStationShop StationB4;
    /// <summary>+0xB8.</summary>
    public EnbShipPip? PipB8;
    /// <summary>+0xBC: the person as the player makes him, counted.</summary>
    public EnbClientAvatarObject? PersonBC;
    /// <summary>+0xC0: the looks he came with.</summary>
    public EnbClientAvatarData? BeforeC0;
    /// <summary>+0x1CC, +0x204, +0x240: the buttons of both pages, of the head and of the body.</summary>
    public readonly EnbUiButtonGadget?[] Buttons1CC = new EnbUiButtonGadget?[14], Head204 = new EnbUiButtonGadget?[15], Body240 = new EnbUiButtonGadget?[11];
    /// <summary>+0x26C: how far each metal is turned.</summary>
    public readonly EnbMatrix3D[] Turned26C = [EnbMatrix3D.Identity, EnbMatrix3D.Identity, EnbMatrix3D.Identity];
    /// <summary>+0x308: the field in which the tattoo is moved; +0x30C / +0x310 where it is, from the left and from below, +0x314 its size, +0x318 the most it can have.</summary>
    public EnbLooksField HeadField308 = EnbLooksField.Empty;
    public Vector3 Tattoo30C = new(0.5f, 0.5f, 1f);
    public float MostSize318 = 1f;
    /// <summary>+0x31C: the palette.</summary>
    public EnbLooksField ColourField31C = EnbLooksField.Empty;
    /// <summary>+0x320: where each of the colours lies on its palette, from the left and from below: the middle until the player has picked one (as in retail; the person's own places are not looked up).</summary>
    public readonly Vector2[] Places320 = new Vector2[7];
    /// <summary>+0x358: the colour that is picked: hair, eyes, skin, the two of the shirt, the two of the trousers.</summary>
    public int Colour358;
    /// <summary>+0x35C: its metal; -1 none.</summary>
    public int Metal35C = -1;
    /// <summary>+0x361: the player is asked something.</summary>
    public bool Asks361;
    /// <summary>+0x368..+0x378.</summary>
    public EnbLooksChoices Hair368, Beards36C, Tattoos370, Goggles374, Ears378;
    /// <summary>+0x380: what the player has; +0x388 what the changes cost.</summary>
    public long Money380, Cost388;
    /// <summary>+0x394: what each of the fourteen changes costs.</summary>
    public readonly int[] Costs394 = new int[EnbAvatarCustomizeData.Count];
    /// <summary>+0x3CC: the server has sent the prices.</summary>
    public bool Known3CC;

    private EnbRenderObjClass? Model => Mesh84.Model1C;

    /// <summary>0054B7B0(the station's view, layer) (RET 8). The station attaches it, then <see cref="Load"/>, which opens it (0069F8F0). While it is there every texture is loaded at once (00BB9654).</summary>
    public EnbAvatarPurchaseInterface(EnbUiView view, in EnbRenderLayer layer, IEnbStationShop station) : base(new EnbBridgeInterfaceMesh("buy_avatar00", -1), view, in layer, 0x3D0)
    {
        StationB4 = station;
        Places320.AsSpan().Fill(new Vector2(0.5f));
        EnbW3DAssetManager.Instance!.Dx8!.InGame = false;
    }

    /// <summary>vt+0x54 AvatarCustomizationScreenInitialize 0054BD30 (raw): a person of its own with the player's looks; it opens itself, on the page of the body, and the server is told that it is open.</summary>
    public override void Load()
    {
        StationB4.ShowBackground(true);
        var sort = new EnbLocalInterfaceSort(this);
        try
        {
            // Not as in retail, which reads through the null: without looks or a model the window stays empty.
            if (StationB4.PlayerLooks is not { } looks || Model is not { } model) return;
            var person = PersonBC = new EnbClientAvatarObject(EnbClientAvatarData.Copy(looks), 1, 1, StationB4.Mirror1338);
            person.SetF204(1);
            person.F231 = 0;
            person.F214 = 1;
            person.F232 = 1;
            BeforeC0 = EnbClientAvatarData.Copy(looks);
            var data = person.AvatarData;
            Tattoo30C = new Vector3(Number(data, 0x30), 1f - Number(data, 0x34), Number(data, 0x38));
            EnbInterfaceLayoutMap.Instance!.Load(EnbGameFiles.Factory, LayoutFile);
            EnbAttachedTexts.Instance!.Add(model);
            MakeButtons(model, s_buttons, Buttons1CC, 1);
            MakeButtons(model, s_head, Head204, ActionHair);
            MakeButtons(model, s_body, Body240, ActionShirt);
            HidePart(model, "turn_down");
            HidePart(model, "turn_up");
            var pip = PipB8 = new EnbShipPip(EnbShipPip.Person);
            pip.SetLights(data.ReadInt32(0x10));
            pip.Init(View48);
            pip.SetLastSortGroup(true);
            pip.Place(new Vector2(640f, 480f), Vector2.Zero, 0x1C);
            Gadgets64.Add(pip, ActionPerson, View48);
            pip.SetObject(person);
            MakeChoices(model, data);
            var escape = new EnbInputEvent { Key = 0x1B };
            Keys4C.Add(in escape, ActionCancel);
            MakeField(model, ref HeadField308, "HEAD_AREA", "HEAD_PULL", ActionHeadField);
            MakeField(model, ref ColourField31C, "COLOR_PALETTE", "PULL_COLOR", ActionColourField);
            MoveColourPuller();
            SetPalette(SkinPalette);
            SetPalette(Palette);
            person.ApplyShipColours(StationB4.Mirror1338);
            person.F232 = 1;
            pip.Exchange(person);
            pip.SetEnabled(true);
            SetView(View48, true);
            ShowPage(PageBody);
            EnbSignalMap.Interface.Connect(0, this, s_onFlash);
            ShowName(model, data);
            ShowMoney(true);
            Client40?.SendStationAction(StationAction, 0);
        }
        finally
        {
            sort.Close();
        }
    }

    /// <summary>vt+0x58 005BB550. (<see cref="Load"/> has opened it: a model that goes into the scene a second time is never freed.)</summary>
    public override void Open()
    {
        if (!Open7C) OpenMesh();
    }

    private void MakeButtons(EnbRenderObjClass model, string[] names, EnbUiButtonGadget?[] to, int action)
    {
        for (int i = 0; i < names.Length; i++)
        {
            if (model.GetSubObjectByName(names[i]) is not { } part) continue; // retail does not ask
            EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(part, false);
            to[i] = new EnbUiButtonGadget(part, in Layer88, 0x55, EnbButtonGadget.DimsHeld | EnbButtonGadget.DimsOff);
            Gadgets64.Add(to[i], action + i, View48);
            part.ReleaseRef();
        }
    }

    private static void HidePart(EnbRenderObjClass model, string name)
    {
        if (model.GetSubObjectByName(name) is not { } part) return;
        part.SetHidden(true);
        part.ReleaseRef();
    }

    /// <summary>0054DA50 and 0054D8A0: a field with its puller. The window's list has it borrowed.</summary>
    private void MakeField(EnbRenderObjClass model, ref EnbLooksField field, string area, string puller, int action)
    {
        if (model.GetSubObjectByName(area) is not { } part) return; // retail does not ask
        EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(part, false);
        field.Gadget00 = new EnbMovingButtonGadget(part, null, in Layer88, 0, 0, 0);
        field.Gadget00.Flags2C |= 0x400;
        field.MoveToGadget();
        part.ReleaseRef();
        field.Puller04 = model.GetSubObjectByName(puller);
        EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(field.Puller04, true);
        Gadgets64.Add(field.Gadget00, action, View48, true, true);
    }

    /// <summary>004C1020 on the player's looks, as the title of the window: the first name, and the second after a space.</summary>
    private static void ShowName(EnbRenderObjClass model, EnbClientAvatarData data)
    {
        Span<byte> name = stackalloc byte[0x2A];
        name.Clear();
        var first = data.Bytes.AsSpan(0xD4, 0x14);
        var second = data.Bytes.AsSpan(0xE8, 0x14);
        int length = Put(first, name);
        if (second[0] != 0)
        {
            name[length++] = (byte)' ';
            Put(second, name[length..]);
        }
        EnbAttachedTexts.Instance!.Get("title_buy_avatar00\0"u8, model).SetTextWidgetText(name, 0);

        static int Put(ReadOnlySpan<byte> from, Span<byte> to)
        {
            from = from.SliceToEnd();
            from.CopyTo(to);
            return from.Length;
        }
    }

    /// <summary>vt+0 0054BA80 -> 0054BAB0.</summary>
    protected override void Destruct()
    {
        EnbW3DAssetManager.Instance!.Dx8!.InGame = true;
        CloseMesh();
        StationB4.ShowBackground(false);
        ColourField31C.Release();
        HeadField308.Release();
        if (PipB8 is { } pip)
        {
            pip.TakeOut();
            pip.Clear();
            Gadgets64.Remove(pip);
            PipB8 = null;
            Hair368.Release();
            Beards36C.Release();
            Tattoos370.Release();
            Goggles374.Release();
            Ears378.Release();
            EnbAttachedTexts.Instance!.Remove(Model);
            EnbInterfaceLayoutMap.Instance!.Release(EnbGameFiles.Factory, LayoutFile);
            EnbSignalMap.Interface.Disconnect(0, this, s_onFlash);
        }
        PersonBC?.ReleaseRef();
        PersonBC = null;
        BeforeC0?.Release();
        BeforeC0 = null;
        base.Destruct();
    }

    // ---- what the server says ----

    /// <summary>00551C40(prices +0x0C of the packet) (RET 4), from the packet 0x83 (0073F570).</summary>
    public void Start(EnbAvatarCustomizeData* prices)
    {
        new ReadOnlySpan<int>(prices->Values, EnbAvatarCustomizeData.Count).CopyTo(Costs394);
        Known3CC = true;
    }

    /// <summary>00551BF0 and written out in many places: 008493F0(before, now) (RET 8; by decompile): what each of the fourteen changes costs is added. One that costs nothing is reported ("Costs.Per_Cost[slot] == 0"
    /// 00BB0A28, line 0x34).</summary>
    private void CountCost()
    {
        if (!Known3CC || PersonBC is not { } person || BeforeC0 is not { } before) return;
        int cost = 0;
        for (int i = 0; i < Costs394.Length; i++)
        {
            if (!IsChanged(i, before, person.AvatarData)) continue;
            if (Costs394[i] == 0) EnbRetailReport.ReportFailIfTriggered(0x00BB0A28, CostFile, 0x34);
            cost = unchecked(cost + Costs394[i]);
        }
        Cost388 = cost;
    }

    /// <summary>008494C0(which, before, now) (by decompile): hair, beard, the colours of hair, skin and eyes, the tattoo with its place, goggles, ears, shirt and its two colours, trousers and theirs. A colour of a person is another one
    /// from 0.0001 on (00AE7850); of the clothes always, but the same metal twice is no change, whatever colour lies under it.</summary>
    private static bool IsChanged(int which, EnbClientAvatarData a, EnbClientAvatarData b)
    {
        return which switch
        {
            0 => Other(0x25),
            1 => Other(0x28),
            2 => Moved(0x3C),
            3 => Moved(0x60),
            4 => Moved(0x54),
            5 => Other(0x2D) || a.Bytes[0x2D] != 0 && Moved(0x30),
            6 => Other(0x27),
            7 => Other(0x26),
            8 => Other(0x22),
            9 => Dyed(0x6C, 0x9C),
            10 => Dyed(0x78, 0xA0),
            11 => Other(0x23),
            12 => Dyed(0x84, 0xA4),
            _ => Dyed(0x90, 0xA8),
        };

        bool Other(int at) => a.Bytes[at] != b.Bytes[at];

        bool Moved(int at)
        {
            for (int i = 0; i < 12; i += 4)
                if (MathF.Abs(Number(a, at + i) - Number(b, at + i)) > 1e-4f) return true;
            return false;
        }

        bool Dyed(int at, int metal)
        {
            int before = a.ReadInt32(metal), now = b.ReadInt32(metal);
            if (before == now && before != -1) return false;
            for (int i = 0; i < 12; i += 4)
                if (Number(a, at + i) != Number(b, at + i)) return true;
            return before != now;
        }
    }

    private static float Number(EnbClientAvatarData data, int at) => BitConverter.Int32BitsToSingle(data.ReadInt32(at));

    // ---- the choices ----

    /// <summary>0054EEC0: what can be chosen for this gender and race, each at what the person has.</summary>
    private void MakeChoices(EnbRenderObjClass model, EnbClientAvatarData data)
    {
        string who = s_genders[data.ReadInt32(0x18)] + s_races[data.ReadInt32(0x10)];
        Take(ref Hair368, who + "hair", null, "HAIR"u8, 0x25);
        Take(ref Beards36C, who + "beard", null, "BEARD"u8, 0x28);
        Take(ref Tattoos370, null, "atattoo", "TATTOO"u8, 0x2D);
        Take(ref Goggles374, who + "GOGGLE", null, "EYE"u8, 0x27);
        Take(ref Ears378, who + "EAR", null, "EAR"u8, 0x26);

        void Take(ref EnbLooksChoices to, string? parts, string? textures, ReadOnlySpan<byte> text, int at)
        {
            to = new EnbLooksChoices(model, parts is null ? default : System.Text.Encoding.ASCII.GetBytes(parts), textures is null ? default : System.Text.Encoding.ASCII.GetBytes(textures), text, false)
            {
                Chosen18 = (sbyte)data.Bytes[at], // 00585CF0
            };
            to.Count();
        }
    }

    private static int Turn(ref EnbLooksChoices choices, bool next)
    {
        if (next) choices.Next();
        else choices.Previous();
        return choices.Chosen18;
    }

    // ---- the colours ----

    /// <summary>The palette's picture (00495FD0 at each place where another colour is picked).</summary>
    private void SetPalette(string name)
    {
        if (Model?.GetSubObjectByName("COLOR_PALETTE") is not { } palette) return;
        var texture = EnbW3DAssetManager.Instance!.GetTexture(name, 0, 0, true);
        EnbClientAvatarObject.ReplaceMaterialTexture(palette, texture, 0);
        texture?.ReleaseRef();
        palette.ReleaseRef();
    }

    /// <summary>00550140(action) (RET 4): another colour is picked, one of the clothes with the metal the person has there.</summary>
    private void PickColour(int action)
    {
        if (action <= ActionSkinColour) Colour358 = action - ActionHairColour;
        else
        {
            Colour358 = action - ActionBodyColour + 3;
            Metal35C = PersonBC!.AvatarData.ReadInt32(0x9C + (Colour358 - 3) * 4);
        }
        MoveColourPuller();
        ShowChosen();
    }

    /// <summary>00550970(metal) (RET 4; raw): on the page of the body.</summary>
    private void SetMetal(int metal)
    {
        if (PageB0 != PageBody) return;
        Metal35C = metal;
        if (Colour358 is >= 3 and <= 6) PersonBC!.SetMetal(Colour358 - 2, metal);
        PersonBC!.ApplyShipColours(StationB4.Mirror1338);
        CountCost();
    }

    /// <summary>0054FFC0 (raw).</summary>
    private void MoveColourPuller() => ColourField31C.PutAt(Model, Places320[Colour358]);

    /// <summary>0054FAA0 (raw), once a frame: the colour under the puller, but none from the very edge.</summary>
    private void StepPalette()
    {
        if (ColourField31C.Drag(Model, out var to) && PersonBC is { } person)
        {
            to = new Vector2(Within(to.X), Within(to.Y));
            var colour = EnbLooksPicture.GetColour(((EnbMovingButtonGadget)ColourField31C.Gadget00!).Object30!, to.X, 1f - to.Y);
            Places320[Colour358] = to;
            var bytes = MemoryMarshal.AsBytes(new ReadOnlySpan<Vector3>(in colour));
            if (Colour358 == 0) person.SetHairColour(bytes, 1);
            else if (Colour358 == 1) person.SetEyeColour(bytes);
            else person.SetColour(Colour358 - 2, colour);
            if (Colour358 >= 3) SetMetal(-1);
            person.ApplyShipColours(StationB4.Mirror1338);
            CountCost();
        }
        (ColourField31C.Gadget00 as EnbMovingButtonGadget)?.Forget();

        static float Within(float part) => !(part >= 0.01f) ? 0.01f : part > 0.99f ? 0.99f : part;
    }

    // ---- the tattoo ----

    /// <summary>0054F390 (raw), once a frame on the page of the head: the tattoo goes with the puller.</summary>
    private void StepField()
    {
        if (HeadField308.Drag(Model, out var to))
        {
            (Tattoo30C.X, Tattoo30C.Y) = (to.X, to.Y);
            SizeTattoo(0);
            CountCost();
        }
        (HeadField308.Gadget00 as EnbMovingButtonGadget)?.Forget();
    }

    /// <summary>0054F6F0(1, 0, 0, 0) (RET 0x10; raw): the puller to the tattoo's place, and the tattoo itself.</summary>
    private void PlaceTattoo()
    {
        HeadField308.PutAt(Model, new Vector2(Tattoo30C.X, Tattoo30C.Y));
        var place = new Vector3(Tattoo30C.X, 1f - Tattoo30C.Y, Tattoo30C.Z);
        PersonBC?.SetHeadMapper(MemoryMarshal.AsBytes(new ReadOnlySpan<Vector3>(in place)));
    }

    /// <summary>005502F0 (raw): the tattoo is another one: whether it can be moved, how large it can be; what cannot be done is not to be seen on the page of the head.</summary>
    private void LookAtTattoo()
    {
        var (movable, scale) = PersonBC!.AvatarData.GetFacialFeatureInStation();
        MostSize318 = scale;
        if (PageB0 == PageHead)
        {
            Show(in HeadField308, movable);
            if (!movable) (Tattoo30C.X, Tattoo30C.Y) = (0.5f, 0.5f);
            bool grows = MostSize318 > 1f;
            Show(Head204[ScaleIn], grows);
            Show(Head204[ScaleOut], grows);
            if (!grows) Tattoo30C.Z = 1f;
        }
        float size = Tattoo30C.Z < MostSize318 ? Tattoo30C.Z : MostSize318;
        Tattoo30C.Z = size > 0.5f ? size : 0.5f;
        SizeTattoo(0);
    }

    /// <summary>00550550(way) (RET 4; raw), in each frame while a button is held: 1 a thirtieth smaller, not below a half; 2 larger, up to what it can have; 0 as it is.</summary>
    private void SizeTattoo(int way)
    {
        float step = Tattoo30C.Z * 0.033333335f; // 00AEF784
        if (way == 1)
        {
            float size = Tattoo30C.Z - step;
            Tattoo30C.Z = size > 0.5f ? size : 0.5f;
            if (Tattoo30C.Z == 0.5f) Head204[ScaleIn]?.SetEnabled(false);
            Head204[ScaleOut]?.SetEnabled(true);
        }
        else if (way == 2)
        {
            float size = step + Tattoo30C.Z;
            Tattoo30C.Z = size < MostSize318 ? size : MostSize318;
            if (Tattoo30C.Z == MostSize318) Head204[ScaleOut]?.SetEnabled(false);
            Head204[ScaleIn]?.SetEnabled(true);
        }
        PlaceTattoo();
        CountCost();
    }

    // ---- what is to be seen ----

    private static void Show(EnbUiButtonGadget? gadget, bool on)
    {
        gadget?.SetEnabled(on);
        gadget?.SetHidden(!on);
    }

    private static void Show(in EnbLooksField field, bool on)
    {
        field.Gadget00?.SetEnabled(on);
        (field.Gadget00 as EnbRenderObjectGadget)?.SetHidden(!on);
        field.Puller04?.SetHidden(!on);
    }

    /// <summary>0054DC20(page, on) (RET 8; raw): what belongs to the head or to the body, with the palette. A woman has no beard; the body has no field for a tattoo.</summary>
    private void ShowPart(int part, bool on)
    {
        if (Model is not { } model) return;
        var texts = EnbAttachedTexts.Instance!;
        var gadgets = part == PageHead ? Head204 : Body240;
        var names = part == PageHead ? s_headTexts : s_bodyTexts;
        for (int i = 0; i < gadgets.Length; i++)
        {
            Show(gadgets[i], on);
            if (names[i] is { } name) texts.Get(name, model).SetHidden(!on);
        }
        Show(in ColourField31C, on);
        if (part == PageBody) Show(in HeadField308, false);
        else if (PersonBC!.AvatarData.ReadInt32(0x18) == 1)
        {
            Show(Head204[BeardLeft], false);
            Show(Head204[BeardRight], false);
            texts.Get(s_headTexts[BeardLeft], model).SetHidden(true);
        }
    }

    /// <summary>0054DFE0(page) (RET 4; raw): one that is shown is not made again. The eye looks from where it did at first: near for the head.</summary>
    private void ShowPage(int page)
    {
        if (PageB0 == page || Model is not { } model || PipB8 is not { } pip || PersonBC is not { } person) return;
        PageB0 = page;
        bool head = page == PageHead;
        ShowPart(head ? PageBody : PageHead, false);
        ShowPart(page, true);
        if (head)
        {
            LookAtTattoo();
            PlaceTattoo();
        }
        if (model.GetSubObjectByName("FRAME_COLOR") is { } frame)
        {
            frame.SetHidden(false);
            frame.ReleaseRef();
        }
        PickColour(head ? ActionHairColour : ActionBodyColour);
        SetPalette(Palette);
        pip.NearDC = head;
        pip.ResetOffset();
        pip.ResetView();
        person.F231 = (byte)(head ? 1 : 0);
        person.F214 = 1;
    }

    /// <summary>00550670 (by decompile): the page and the colour that are chosen go on flashing.</summary>
    private void ShowChosen()
    {
        for (int i = 0; i < 2; i++) Flash(Buttons1CC[i], PageB0 == i + 1, false);
        for (int i = 0; i < 7; i++) Flash(i < 3 ? Head204[HeadColours + i] : Body240[BodyColours + i - 3], Colour358 == i, i is 0 or 3);

        static void Flash(EnbUiButtonGadget? gadget, bool on, bool again)
        {
            if (gadget is null) return;
            if (!on)
            {
                gadget.Flags2C &= ~0x800u;
                gadget.StopFlash();
                return;
            }
            if (again) gadget.StopFlash();
            gadget.Flags2C |= 0x800;
            gadget.StartFlash(false, null);
        }
    }

    /// <summary>00551B20(on) (RET 4).</summary>
    private void SetReady(bool on)
    {
        foreach (var gadget in Buttons1CC) gadget?.SetEnabled(on);
        foreach (var gadget in Head204) gadget?.SetEnabled(on);
        foreach (var gadget in Body240) gadget?.SetEnabled(on);
        PipB8?.SetEnabled(on);
        ColourField31C.Gadget00?.SetEnabled(on);
        HeadField308.Gadget00?.SetEnabled(on);
    }

    // ---- the frame ----

    /// <summary>vt+0x60 0054CAE0.</summary>
    public override void Step()
    {
        if (PipB8 is null) return; // it is empty
        StepButtons(PipB8);
        bool asked = (View48?.Object34 as IEnbViewQuestion)?.Open7C ?? false;
        if (asked != Asks361)
        {
            Asks361 = asked;
            SetReady(!asked);
            if (!asked) ShowChosen();
        }
        StepAnswers();
        if (PipB8 is not { } pip) return; // the station has let the window go
        if (PageB0 == PageHead) StepField();
        ShowMoney(false);
        StepPalette();
        StepMetals();
        pip.Step();
        (pip.Object54 as EnbClientAvatarObject)?.AnimateFrame();
        base.Step();
    }

    /// <summary>0054E3C0 (raw): the buttons that are held. (The one for up and down is let go only when neither is held.)</summary>
    private void StepButtons(EnbShipPip pip)
    {
        if (Held(Buttons1CC[TurnLeft])) pip.TurnB8.X = -TurnSpeed;
        else if (Held(Buttons1CC[TurnRight])) pip.TurnB8.X = TurnSpeed;
        else pip.TurnB8 = default;
        if (Held(Buttons1CC[PanRight])) pip.MoveC0.X = -PanSpeed;
        else if (Held(Buttons1CC[PanLeft])) pip.MoveC0.X = PanSpeed;
        else if (Held(Buttons1CC[PanUp])) pip.MoveC0.Y = -PanSpeed;
        else if (Held(Buttons1CC[PanDown])) pip.MoveC0.Y = PanSpeed;
        else pip.MoveC0 = default;
        if (Held(Buttons1CC[ZoomIn])) pip.ZoomC8 = -ZoomSpeed;
        else if (Held(Buttons1CC[ZoomOut])) pip.ZoomC8 = ZoomSpeed;
        else pip.ZoomC8 = 0f;
        if (PageB0 != PageHead) return;
        if (Held(Head204[ScaleIn])) SizeTattoo(1);
        else if (Held(Head204[ScaleOut])) SizeTattoo(2);

        static bool Held(EnbGadget? gadget) => gadget is not null && (EnbGadget.StickyLeft == gadget || EnbGadget.StickyRight == gadget);
    }

    /// <summary>00551520(anew) (RET 4; raw), once a frame: "Credits: 1,234,567" when it is another number; "Cost: 1,234" in every frame.</summary>
    private void ShowMoney(bool anew)
    {
        if (Model is not { } model) return;
        EnbAuxDataName name = default;
        name.Construct(s_money);
        var money = EnbAuxDataTrees.FindUInt64(Client40?.GetSClient() is { } client ? client.PlayerTree12C0 : null, &name);
        Span<byte> text = stackalloc byte[9 + EnbNumberText.Size];
        if (money != null && (anew ? money->Property.State != 0 : money->Property.State > 1))
        {
            Money380 = (long)money->Value;
            "Credits: "u8.CopyTo(text);
            EnbNumberText.Write(Money380, true, text[9..]);
            EnbAttachedTexts.Instance!.Get("credits_buy_avatar00\0"u8, model).SetTextWidgetText(text, 0);
        }
        "Cost: "u8.CopyTo(text);
        EnbNumberText.Write(Cost388, true, text[6..]);
        EnbAttachedTexts.Instance!.Get("cost_buy_avatar00\0"u8, model).SetTextWidgetText(text, 0);
    }

    /// <summary>00550A10 (raw): the three metals turn, the chosen one faster: 2 against 0.3 in a second; each by its own matrix, which its bone gets too.</summary>
    private void StepMetals()
    {
        if (PageB0 != PageBody || Model is not { } model) return;
        var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
        float time = EnbX87.MulU32(dx8.TextureClock - dx8.PreviousTextureClock, 0.001f);
        float slow = time * 0.3f, fast = time + time;
        for (int i = 0; i < 3; i++)
        {
            if (Body240[Metals + i] is not { Object30: { } metal } gadget) continue;
            metal.ValidateTransform();
            var place = metal.Transform;
            ref var turned = ref Turned26C[i];
            EnbMatrix3D.ApplyRotationC(ref turned, Metal35C == i ? fast : slow);
            int bone = model.GetBoneIndex(s_body[Metals + i]);
            model.CaptureBone(bone);
            model.ControlBone(bone, in turned, false);
            var at = turned;
            (at.M14, at.M24, at.M34) = (place.M14, place.M24, place.M34);
            metal.SetTransform(in at);
            gadget.FollowFlashObject();
        }
    }

    // ---- what the player does ----

    /// <summary>00551A80: the answers: yes, and the looks are the player's and the window goes; every other one only closes the question.</summary>
    private void StepAnswers()
    {
        if (View48?.Object34 is not IEnbViewQuestion { Open7C: true } question) return;
        int answer = question.TakeAnswer(AskToBuy);
        if (answer != 0)
        {
            if (answer == 1)
            {
                Buy();
                StationB4.CloseInterface();
            }
            question.Close();
        }
        if (question.TakeAnswer(NeedFunds) != 0) question.Close();
        if (question.TakeAnswer(NoChanges) != 0) question.Close();
    }

    /// <summary>AvatarCustomizationSubmitAppearanceChanges 0054EC30.</summary>
    private void Buy()
    {
        var looks = PersonBC!.AvatarData;
        StationB4.TakeLooks(looks);
        Client40?.SendAvatarLooks(looks);
    }

    /// <summary>00551900 (raw): what has not changed is not bought; what costs more than the player has neither; else he is asked, "Total changes cost %s credits. Proceed with update?" (00B7AC30).</summary>
    private void AskWhetherToBuy()
    {
        if (View48?.Object34 is not IEnbViewQuestion question) return;
        if (Cost388 == 0)
        {
            question.Ask(NoChanges, default, 0x140);
            return;
        }
        if (Money380 < Cost388)
        {
            question.Ask(NeedFunds, default, 0x140);
            return;
        }
        Span<byte> number = stackalloc byte[EnbNumberText.Size];
        int length = EnbNumberText.Write(Cost388, false, number);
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

    /// <summary>vt+0x68 0054CBC0(action) (RET 4): before the server has sent the prices everything is used up and does nothing, the way out too; nothing while he is asked something.</summary>
    public override bool OnAction(int action)
    {
        if (!Known3CC) return true;
        if (Asks361 || PipB8 is not { } pip || PersonBC is not { } person) return false;
        switch (action)
        {
            case ActionHead:
            case ActionBody:
                ShowPage(action);
                ShowChosen();
                Click();
                return true;
            case ActionTurn:
                pip.ResetView();
                break;
            case ActionPan:
                pip.ResetOffset();
                break;
            case ActionBuy:
                AskWhetherToBuy();
                Click();
                return true;
            case ActionCancel:
                StationB4.CloseInterface();
                Click();
                return true;
            case ActionHair:
            case ActionHair + 1:
                // 0054E950: a woman is not bald.
                int hair = Turn(ref Hair368, action != ActionHair);
                if (hair == 0 && person.AvatarData.ReadInt32(0x18) == 1) hair = Turn(ref Hair368, action != ActionHair);
                person.SetHair(hair, true);
                Changed(person);
                break;
            case ActionBeard:
            case ActionBeard + 1:
                person.SetBeard(Turn(ref Beards36C, action != ActionBeard), true);
                Changed(person);
                break;
            case ActionTattoo:
            case ActionTattoo + 1:
                person.SetTattooAndRefreshHeadResources((sbyte)Turn(ref Tattoos370, action != ActionTattoo));
                LookAtTattoo();
                pip.Exchange(person);
                CountCost();
                break;
            case ActionGoggles:
            case ActionGoggles + 1:
                person.SetGoggles(Turn(ref Goggles374, action != ActionGoggles), true);
                EnbWW3D.MeshRenderer!.Invalidate();
                Changed(person);
                break;
            case ActionEars:
            case ActionEars + 1:
                person.SetEars(Turn(ref Ears378, action != ActionEars), true);
                EnbWW3D.MeshRenderer!.Invalidate();
                Changed(person);
                break;
            case ActionHairColour:
            case ActionEyeColour:
            case ActionSkinColour:
                SetPalette(action == ActionSkinColour ? SkinPalette : Palette);
                PickColour(action);
                break;
            case >= ActionShirt and < ActionTrousers + 2:
                Dress(person, action);
                Changed(person);
                break;
            case >= ActionBodyColour and < ActionBodyColour + 4:
                PickColour(action);
                break;
            case >= ActionMetal and < ActionMetal + 3:
                SetMetal(action - ActionMetal);
                break;
            default:
                return false;
        }
        EnbRslSoundSystem.LoadAudioResource("ButtonClick02.wav"u8, 2);
        return true;
    }

    private static void Click() => EnbRslSoundSystem.LoadAudioResource("Login_Mouse_Click"u8, 2);

    private void Changed(EnbClientAvatarObject person)
    {
        person.ApplyShipColours(StationB4.Mirror1338);
        PipB8!.Exchange(person);
        CountCost();
    }

    /// <summary>0054E690 and 0054E7F0: the next of three shirts or trousers, or the one before.</summary>
    private static void Dress(EnbClientAvatarObject person, int action)
    {
        int shirt = (sbyte)person.AvatarData.Bytes[0x22], trousers = (sbyte)person.AvatarData.Bytes[0x23];
        if (action < ActionTrousers) shirt = Other(shirt, action == ActionShirt);
        else trousers = Other(trousers, action == ActionTrousers);
        person.BuildBody((sbyte)shirt, (sbyte)trousers, 1);

        static int Other(int kind, bool before) => !before ? (kind + 1) % 3 : kind - 1 < 0 ? 2 : kind - 1;
    }

    /// <summary>00551320(event, gadget) (RET 8), on the interface's map with the key 0: a sound when the mouse comes onto one of the pages, the purchase or the way out. (No gadget: reported, 00B76BEC, line 0x8A6.)</summary>
    private void OnFlash(ref EnbFlashingGadgetEvent e)
    {
        if (e.Gadget is not { } gadget)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B76BEC, File, 0x8A6);
            return;
        }
        if (!gadget.Flash20.Present || (gadget.Flags2C & 4) == 0) return;
        if (Array.IndexOf(Buttons1CC, gadget as EnbUiButtonGadget) is 0 or 1 or Review or Cancel) EnbRslSoundSystem.LoadAudioResource("Login_Mouse_Over_Buttons"u8, 2);
    }
}
