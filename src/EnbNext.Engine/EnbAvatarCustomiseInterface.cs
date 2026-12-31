using System.Numerics;
using System.Runtime.InteropServices;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>What the screen of a new character's looks has of the login task (tsk_login.cpp).</summary>
public interface IEnbLooksTask : IEnbCharacterViewTask
{
    /// <summary>+0x28: the screen before this one.</summary>
    int ModeBefore28 { get; }
    /// <summary>vt+0x54: the screen after this one.</summary>
    void GoNext();
    /// <summary>vt+0x58: the one before.</summary>
    void GoBack();
}

/// <summary>The looks of a new character (0x2F8 bytes, vtable 00AEF9BC; ui_avatr.cpp 00553A40..0055C640), a window on <see cref="EnbCharacterView"/> with the model FE_AVATAR00: the person in the
/// middle, turned by the mouse or the buttons (<see cref="EnbShipPip"/>), and three pages: man or woman; the head with its parts, three colours and a tattoo that is dragged to its place; the body
/// with its clothes, four colours with a metal each, and a field for its height and weight. What the player makes goes to the view's <see cref="EnbCharacterView.Looks88"/> when the window is left.
/// Type: base +0x84, +0x2F8. <para>The functions are single precision, as the client's FPU is. Oddities that are kept: a chance (<see cref="ActionRandom"/>) does not tell the choices what it took, so
/// the arrows go on from the number before; the tattoo 3 has no place of its own then; the question whether to leave takes the fields away only when somebody else asked it.</para> <para>Left out, for
/// nobody asks for them: the constructor's third argument (the view gives 0, 0067927B), the chance in 0055A550 (always 0) and the places kept in 00557950 (always 0). Not called: 00554992,
/// 00554E45, 00555F60, 005571D0, 00558000, 00559000, 005598A0, 005598D0, 0055AFD0, 0055C350.</para></summary>
public sealed class EnbAvatarCustomiseInterface : EnbInterfaceWindow
{
    /// <summary>00B7B80C: ui_avatr.cpp.</summary>
    private const uint File = 0x00B7B80C;
    /// <summary>The pages (+0x88); 3 before the first.</summary>
    public const int PageGender = 0, PageHead = 1, PageBody = 2;
    /// <summary>What a button does. The arrows of the head are 0x12 to 0x1F, its colours 0x20 to 0x22; the arrows of the body 0x26 to 0x29, its colours 0x2A to 0x2D.</summary>
    public const int ActionGender = 1, ActionHead = 2, ActionBody = 3, ActionRandom = 4, ActionTurn = 5, ActionPan = 10, ActionContinue = 0xF, ActionBack = 0x10,
        ActionHair = 0x12, ActionBeard = 0x14, ActionHeadShape = 0x16, ActionFace = 0x18, ActionTattoo = 0x1A, ActionGoggles = 0x1C, ActionEars = 0x1E,
        ActionHairColour = 0x20, ActionEyeColour = 0x21, ActionSkinColour = 0x22, ActionShirt = 0x26, ActionTrousers = 0x28, ActionBodyColour = 0x2A,
        ActionTaller = 0x2E, ActionSmaller = 0x2F, ActionThinner = 0x30, ActionHeavier = 0x31, ActionMetal = 0x32, ActionQuit = 0x3A;
    private const int ActionPerson = 0x36, ActionBodyField = 0x37, ActionHeadField = 0x38, ActionColourField = 0x39;
    // The places of some buttons in Buttons98.
    private const int Random = 3, TurnLeft = 5, TurnRight = 6, ZoomIn = 7, ZoomOut = 8, PanUp = 10, PanDown = 11, PanLeft = 12, PanRight = 13, Confirm = 14, Exit = 15;
    // ... in HeadD8 and Body124.
    private const int BeardLeft = 2, BeardRight = 3, HeadColours = 14, ScaleIn = 17, ScaleOut = 18, BodyColours = 4, Metals = 12;
    /// <summary>00AEF964, 00AEF968, 00AEF96C: how fast a button turns, moves and brings nearer.</summary>
    private const float TurnSpeed = 2f, PanSpeed = 0.75f, ZoomSpeed = 1f;
    private const string SkinPalette = "fa_skin_color.tga", Palette = "fa_avatar_color.tga";

    private static ReadOnlySpan<byte> LayoutFile => "fa_fe_avatar00.ini\0"u8;

    /// <summary>00B7AF84.</summary>
    private static readonly string[] s_buttons = ["gender_tab", "head_tab", "body_tab", "random", "turn", "turn_left", "turn_right", "zoom_in", "zoom_out", "pan", "pan_up", "pan_down", "pan_left", "pan_right",
        "confirm", "exit"];
    /// <summary>00B7B004, and what is written on each: (<see cref="s_headTexts"/>).</summary>
    private static readonly string[] s_head = ["hair_left", "hair_right", "beard_left", "beard_right", "head_type_left", "head_type_right", "face_left", "face_right", "tattoo_left", "tattoo_right",
        "eye_left", "eye_right", "ear_left", "ear_right", "hair_color", "eye_color", "skin_color", "scale_in", "scale_out"];
    private static readonly byte[]?[] s_headTexts = [T("style_fe_avatar00"), T("hair_title_fe_avatar00"), T("beard_fe_avatar00"), T("face_title_fe_avatar00"), T("head_type_fe_avatar00"), T("acc_title_fe_avatar00"),
        T("face_type_fe_avatar00"), T("face_type_fe_avatar00"), T("details_fe_avatar00"), T("details_fe_avatar00"), T("glasses_fe_avatar00"), T("glasses_fe_avatar00"), T("ear_fe_avatar00"), T("ear_fe_avatar00"),
        T("hair_color_fe_avatar00"), T("eye_color_fe_avatar00"), T("skin_color_fe_avatar00"), T("head_text_fe_avatar00"), null];
    /// <summary>00B7B09C.</summary>
    private static readonly string[] s_body = ["shirt_style_lef", "shirt_style_rig", "pant_style_left", "pant_style_righ", "p_shirt_color", "s_shirt_color", "p_pant_color", "s_pant_color",
        "move_up", "move_down", "move_left", "move_right", "metal00", "metal01", "metal02"];
    private static readonly byte[]?[] s_bodyTexts = [T("shirt_style_fe_avatar00"), T("body_title_fe_avatar00"), T("pant_style_fe_avatar00"), T("cloth_title_fe_avatar00"), T("p_shirt_color_fe_avatar00"),
        T("s_shirt_color_fe_avatar00"), T("p_pant_color_fe_avatar00"), T("s_pant_color_fe_avatar00"), T("height_text_fe_avatar00"), T("height_var_fe_avatar00"), T("weight_text_fe_avatar00"),
        T("weight_var_fe_avatar00"), T("metals_fe_avatar00"), T("body_text_fe_avatar00"), null];

    private static byte[] T(string name) => System.Text.Encoding.ASCII.GetBytes(name + "\0");

    /// <summary>00B7B114 and 00B7B11C: how the names of a person's parts begin.</summary>
    private static readonly string[] s_genders = ["AM", "AF"], s_races = ["T", "J", "P"];
    /// <summary>00B7B128: the picture the metals mirror, by race.</summary>
    private static ReadOnlySpan<int> Mirrors => [100003, 100004, 100002];
    /// <summary>00B7B134, 00B7B14C, 00B7B164, 00B7B17C, by race and gender: the least weight in pounds and what each side of the field adds to it, the least height in inches and what the field adds.</summary>
    private static ReadOnlySpan<int> LeastWeights => [150, 110, 150, 110, 200, 160];
    private static ReadOnlySpan<int> MoreWeights => [50, 35, 50, 25, 60, 30];
    private static ReadOnlySpan<int> LeastHeights => [64, 60, 68, 64, 72, 68];
    private static ReadOnlySpan<int> MoreHeights => [18, 16, 16, 14, 18, 16];

    private static readonly EnbSignalHandler<EnbFlashingGadgetEvent> s_onFlash =
        static (object target, ref EnbFlashingGadgetEvent e, nuint key, object? sender) => ((EnbAvatarCustomiseInterface)target).OnFlash(ref e);

    /// <summary>+0x88: the page.</summary>
    public int Page88 = 3;
    /// <summary>+0x8C.</summary>
    public readonly EnbCharacterView View8C;
    /// <summary>+0x90.</summary>
    public readonly IEnbLooksTask Task90;
    /// <summary>+0x94: the person.</summary>
    public EnbShipPip? Pip94;
    /// <summary>+0x98, +0xD8, +0x124: the buttons of every page, of the head and of the body.</summary>
    public readonly EnbUiButtonGadget?[] Buttons98 = new EnbUiButtonGadget?[16], HeadD8 = new EnbUiButtonGadget?[19], Body124 = new EnbUiButtonGadget?[15];
    /// <summary>+0x160: the field of the body; +0x164 / +0x168 how heavy and how tall, 0 to 1.</summary>
    public EnbLooksField BodyField160 = EnbLooksField.Empty;
    public Vector2 Body164 = new(0.5f);
    /// <summary>+0x16C: the field in which the tattoo is moved; +0x170 / +0x174 where it is, +0x178 its size, +0x17C the most it can have.</summary>
    public EnbLooksField HeadField16C = EnbLooksField.Empty;
    public Vector3 Tattoo170 = new(0.5f, 0.5f, 1f);
    public float MostSize17C = 1f;
    /// <summary>+0x180: the palette.</summary>
    public EnbLooksField ColourField180 = EnbLooksField.Empty;
    /// <summary>+0x184: where each of the colours lies on its palette, from the left and from below.</summary>
    public readonly Vector2[] Places184 = new Vector2[7];
    /// <summary>+0x1BC: the colour that is picked (<see cref="EnbPaletteColour"/>, but 1 the eyes and 2 the skin).</summary>
    public int Colour1BC;
    /// <summary>+0x1C0: its metal; -1 none.</summary>
    public int Metal1C0 = -1;
    /// <summary>+0x1C5: the player is asked whether to leave. (+0x1C4 and +0x1C6 to +0x1C9, which would stop the buttons too, are never set.)</summary>
    public bool Asks1C5;
    /// <summary>+0x1CC, with +0x2D8 whether it is there: the man while a woman is made, or the other way.</summary>
    public EnbClientAvatarData? Other1CC;
    /// <summary>+0x2DC..+0x2F4.</summary>
    public EnbLooksChoices Heads2DC, Hair2E0, Beards2E4, Faces2E8, Tattoos2EC, Goggles2F0, Ears2F4;

    private EnbRenderObjClass? Model => View8C.Models1B8[0];
    private EnbClientAvatarObject? Person => View8C.Person194;

    /// <summary>AvatarCreationControllerCtor 00553AF0(view, layer, 0) (RET 0xC; raw).</summary>
    public EnbAvatarCustomiseInterface(EnbCharacterView view, IEnbSceneClass? scene, IEnbLooksTask task) : base(view, scene, 0x2F8)
    {
        View8C = view;
        Task90 = task;
        Places184.AsSpan().Fill(new Vector2(0.5f));
        var layer = new EnbRenderLayer();
        layer.SetScene(scene);
        layer.SetCamera(view.GetUiCamera());
        var sort = new EnbLocalInterfaceSort(this);
        try
        {
            Make(in layer);
            EnbSignalMap.Interface.Connect(0, this, s_onFlash);
        }
        finally
        {
            sort.Close();
            layer.Release();
        }
    }

    private void Make(in EnbRenderLayer layer)
    {
        var view = View8C;
        view.DropMarkedModels();
        view.StopPlay(0);
        view.SetModel(0, "fe_avatar00");
        view.Camera68!.SetClipPlanes(1f, 500f);
        if (view.Models1B8[1] is null)
        {
            view.SetModel(1, "FE01C");
            view.SetCamera(Vector3.Zero, new Vector3(0f, -90f, -90f), 60f);
            view.ShowPerson(view.Looks88, false);
            view.Person194!.F232 = 1;
        }
        view.ShowPlatform(false);
        EnbInterfaceLayoutMap.Instance!.Load(EnbGameFiles.Factory, LayoutFile);
        // Not as in retail, which goes on without the model or the person and ends: the window stays empty.
        if (Model is not { } model || Person is not { } person) return;
        EnbAttachedTexts.Instance!.Add(model);
        MakeButtons(model, in layer, s_buttons, Buttons98, 1);
        MakeButtons(model, in layer, s_head, HeadD8, 0x12);
        MakeButtons(model, in layer, s_body, Body124, 0x26);
        HidePart(model, "turn_down");
        HidePart(model, "turn_up");
        int race = person.AvatarData.ReadInt32(0x10);
        var pip = Pip94 = new EnbShipPip(EnbShipPip.Person);
        pip.SetLights(race);
        pip.Init(view);
        pip.SetSortFrom(1, null);
        pip.Place(new Vector2(640f, 480f), Vector2.Zero, 0x1C);
        Gadgets64.Add(pip, ActionPerson, View48);
        pip.SetObject(person);
        MakeChoices();
        AddKey(0x1B, ActionQuit);
        AddKey(0xD, ActionContinue);
        MakeField(model, ref BodyField160, "BODY_AREA", "BODY_PULL", ActionBodyField, in layer);
        MakeField(model, ref HeadField16C, "HEAD_AREA", "HEAD_PULL", ActionHeadField, in layer);
        MakeField(model, ref ColourField180, "COLOR_PALETTE", "PULL_COLOR", ActionColourField, in layer);
        MoveColourPuller();
        if (Task90.ModeBefore28 == 6) TakePlaces(); // back from the ship
        else TakeFirstColours();
        var assets = EnbW3DAssetManager.Instance!;
        if ((uint)race < (uint)Mirrors.Length) view.Reflections3A4?.BuildReflectionTextures(assets.Dx8!, assets, Mirrors[race], 1); // retail reads on
        person.ApplyShipColours(view.Reflections3A4);
        person.F232 = 1;
        pip.Exchange(person);
        ShowPart(0, true);
        pip.SetEnabled(true);
        ShowGender();
        ShowPage(PageGender);
        view.StopSpeech();
        Narrate("AvatarCreationIntro\0"u8, "1492_00_347se.mp3\0"u8, default, default);
    }

    private void MakeButtons(EnbRenderObjClass model, in EnbRenderLayer layer, string[] names, EnbUiButtonGadget?[] to, int action)
    {
        for (int i = 0; i < names.Length; i++)
        {
            if (model.GetSubObjectByName(names[i]) is not { } part) continue; // retail does not ask
            EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(part, false);
            to[i] = new EnbUiButtonGadget(part, in layer, 0x55, EnbButtonGadget.DimsHeld | EnbButtonGadget.DimsOff);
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

    private void AddKey(ushort key, int action)
    {
        var e = new EnbInputEvent { Key = key };
        Keys4C.Add(in e, action);
    }

    /// <summary>00556290 and 005560E0 (raw), the same for each of the three: a field with its puller. The window's list has it borrowed.</summary>
    private void MakeField(EnbRenderObjClass model, ref EnbLooksField field, string area, string puller, int action, in EnbRenderLayer layer)
    {
        if (model.GetSubObjectByName(area) is not { } part) return; // retail does not ask
        EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(part, false);
        field.Gadget00 = new EnbMovingButtonGadget(part, null, in layer, 0, 0, 0);
        field.Gadget00.Flags2C |= 0x400;
        field.MoveToGadget();
        part.ReleaseRef();
        field.Puller04 = model.GetSubObjectByName(puller);
        EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(field.Puller04, true);
        Gadgets64.Add(field.Gadget00, action, View48, true, true);
    }

    /// <summary>vt+0 00554B20 -> 00554B50 (raw of the pip's part). The room (model 1) and the person stay for the next screen.</summary>
    protected override void Destruct()
    {
        CloseBase();
        ColourField180.Release();
        HeadField16C.Release();
        BodyField160.Release();
        if (Pip94 is { } pip)
        {
            pip.TakeOut();
            pip.Clear();
            Gadgets64.Remove(pip);
            Pip94 = null;
        }
        DropChoices();
        EnbAttachedTexts.Instance!.Remove(Model);
        EnbInterfaceLayoutMap.Instance!.Release(EnbGameFiles.Factory, LayoutFile);
        View8C.DropModel(0);
        EnbSignalMap.Interface.Disconnect(0, this, s_onFlash);
        Other1CC?.Release();
        Other1CC = null;
        base.Destruct();
    }

    // ---- the choices ----

    /// <summary>00559900 (raw): what can be chosen for this gender and race, each at what the person has.</summary>
    private void MakeChoices()
    {
        DropChoices();
        if (Model is not { } model || Person is not { } person) return;
        var data = person.AvatarData;
        int gender = data.ReadInt32(0x18), race = data.ReadInt32(0x10);
        string who = s_genders[gender] + s_races[race];
        Take(ref Heads2DC, who + "head", null, "HEAD"u8, 0x11C);
        Take(ref Hair2E0, who + "hair", null, "HAIR"u8, 0x11D);
        Take(ref Beards2E4, who + "beard", null, "BEARD"u8, 0x120);
        Take(ref Faces2E8, who + "head" + EnbClientAvatarObject.Zd((sbyte)data.Bytes[0x11C - 0xF8], 2), who + "FACETEX", "FACE"u8, 0x124);
        Take(ref Tattoos2EC, null, "atattoo", "TATTOO"u8, 0x125);
        Take(ref Goggles2F0, who + "GOGGLE", null, "EYE"u8, 0x11F);
        Take(ref Ears2F4, who + "EAR", null, "EAR"u8, 0x11E);

        void Take(ref EnbLooksChoices to, string? parts, string? textures, ReadOnlySpan<byte> text, int at)
        {
            to = new EnbLooksChoices(model, parts is null ? default : System.Text.Encoding.ASCII.GetBytes(parts), textures is null ? default : System.Text.Encoding.ASCII.GetBytes(textures), text, false)
            {
                Chosen18 = (sbyte)data.Bytes[at - 0xF8], // 00585CF0
            };
            to.Count();
        }
    }

    /// <summary>00559F30.</summary>
    private void DropChoices()
    {
        Heads2DC.Release();
        Hair2E0.Release();
        Beards2E4.Release();
        Faces2E8.Release();
        Tattoos2EC.Release();
        Goggles2F0.Release();
        Ears2F4.Release();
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

    private static readonly EnbPaletteColour[] s_colours = [EnbPaletteColour.Hair, EnbPaletteColour.Eye, EnbPaletteColour.Skin, EnbPaletteColour.ShirtPrimary, EnbPaletteColour.ShirtSecondary,
        EnbPaletteColour.PantsPrimary, EnbPaletteColour.PantsSecondary];

    /// <summary>00557950(colour, with which a person begins, 0) (RET 0xC; raw): the colour from the place avatardef.ini has for it, or from any (the clothes then with any metal, or none).</summary>
    private void TakeColour(int colour, bool first)
    {
        if (Person is not { } person) return;
        Vector2 at;
        if (first) at = person.AvatarData.GetPaletteOffset(s_colours[colour]);
        else
        {
            at.X = AnyPart();
            at.Y = AnyPart();
        }
        if (Model?.GetSubObjectByName("COLOR_PALETTE") is not { } palette) return; // retail does not ask
        SetColour(person, colour, EnbLooksPicture.GetColour(palette, at.X, at.Y));
        if (colour >= 3 && !first) person.SetMetal(colour - 2, EnbGameRandom.Bdbb84.Pick(-1, 2));
        Places184[colour] = new Vector2(at.X, 1f - at.Y);
        MoveColourPuller();
        palette.ReleaseRef();
    }

    private static void SetColour(EnbClientAvatarObject person, int colour, Vector3 value)
    {
        var bytes = MemoryMarshal.AsBytes(new ReadOnlySpan<Vector3>(in value));
        if (colour == 0) person.SetHairColour(bytes, 1);
        else if (colour == 1) person.SetEyeColour(bytes);
        else person.SetColour(colour - 2, value);
    }

    private void TakeFirstColours()
    {
        SetPalette(SkinPalette);
        TakeColour(2, true);
        SetPalette(Palette);
        for (int i = 0; i < 7; i++)
            if (i != 2) TakeColour(i, true);
    }

    // 0 to 1 in hundredths.
    private static float AnyPart() => EnbGameRandom.Bdbb84.Pick(0, 100) * 0.01f;

    /// <summary>0055B110(action) (RET 4; raw): another colour is picked, with the metal the person has there.</summary>
    private void PickColour(int action)
    {
        if (action is >= ActionHairColour and <= ActionSkinColour) Colour1BC = action - ActionHairColour;
        else
        {
            Colour1BC = action - ActionBodyColour + 3;
            Metal1C0 = Person!.AvatarData.ReadInt32(0x194 - 0xF8 + (Colour1BC - 3) * 4);
        }
        MoveColourPuller();
        ShowChosen();
    }

    /// <summary>0055B9A0(metal) (RET 4): on the page of the body.</summary>
    private void SetMetal(int metal)
    {
        if (Page88 != PageBody) return;
        Metal1C0 = metal;
        if (Colour1BC is >= 3 and <= 6) Person!.SetMetal(Colour1BC - 2, metal);
        Person!.ApplyShipColours(View8C.Reflections3A4);
    }

    // ---- the three fields ----

    // The bone of the puller, moved so that it stands at a place of the screen. That of the palette keeps its depth, the other two have none.
    private void PutPuller(in EnbLooksField field, in EnbAABoxClass box, float x, float y)
    {
        if (Model is not { } model || field.Puller04 is not { } puller) return; // retail does not ask
        int bone = model.GetSubObjectBoneIndex(puller);
        model.CaptureBone(bone);
        puller.ValidateTransform();
        var at = puller.Transform;
        at.M14 = x - box.Center.X;
        at.M24 = y - box.Center.Y;
        if (field.Gadget00 != ColourField180.Gadget00) at.M34 = 0f;
        model.ControlBone(bone, in at, false);
    }

    private void PutPullerAt(in EnbLooksField field, Vector2 at)
    {
        if (field.Gadget00 is not { } gadget) return; // retail does not ask
        gadget.GetBox(out var box);
        float left = box.Center.X - box.Extent.X, below = box.Center.Y - box.Extent.Y;
        PutPuller(in field, in box, (float)((float)(box.Extent.X + box.Extent.X) * at.X) + left, (float)((float)(box.Extent.Y + box.Extent.Y) * at.Y) + below);
    }

    /// <summary>0055AE50 (raw).</summary>
    private void MoveColourPuller() => PutPullerAt(in ColourField180, Places184[Colour1BC]);

    /// <summary>The first half of 0055A1F0 and 0055A960 (raw): where the player drags the puller to, as a part of the field, from the left and from below; it goes there. False: it is not dragged.</summary>
    private bool Drag(ref EnbLooksField field, out Vector2 to)
    {
        to = default;
        if (field.Gadget00 is not EnbMovingButtonGadget gadget) return false; // retail does not ask
        if (gadget.Pressed64) field.Drags08 = true;
        if (!gadget.Pressed64 && !gadget.Held65 || !field.Drags08)
        {
            field.Drags08 = false;
            return false;
        }
        gadget.GetBox(out var box);
        EnbInputHandlers.GetMousePosition(out float x, out float y);
        x = (float)(x * 640f) - 320f;
        y = 240f - (float)(y * 480f);
        float left = box.Center.X - box.Extent.X, right = box.Extent.X + box.Center.X, below = box.Center.Y - box.Extent.Y, above = box.Extent.Y + box.Center.Y;
        if (x >= right) x = right;
        if (!(x > left)) x = left;
        if (y >= above) y = above;
        if (!(y > below)) y = below;
        PutPuller(in field, in box, x, y);
        to = new Vector2((x - left) / (box.Extent.X + box.Extent.X), (y - below) / (box.Extent.Y + box.Extent.Y));
        return true;
    }

    /// <summary>0055A1F0(which) (RET 4; raw), once a frame on the pages with a field: the body (0) or the tattoo (1) goes with the puller.</summary>
    private void StepField(bool tattoo)
    {
        ref var field = ref tattoo ? ref HeadField16C : ref BodyField160;
        if (Drag(ref field, out var to))
        {
            if (!tattoo) SetBody(to);
            else
            {
                (Tattoo170.X, Tattoo170.Y) = (to.X, to.Y);
                SizeTattoo(0);
            }
        }
        (field.Gadget00 as EnbMovingButtonGadget)?.Forget();
    }

    /// <summary>0055A960 (raw), once a frame: the colour under the puller, but none from the very edge.</summary>
    private void StepPalette()
    {
        if (Drag(ref ColourField180, out var to) && Person is { } person)
        {
            to = new Vector2(Within(to.X), Within(to.Y));
            var colour = EnbLooksPicture.GetColour(((EnbMovingButtonGadget)ColourField180.Gadget00!).Object30!, to.X, 1f - to.Y);
            Places184[Colour1BC] = to;
            SetColour(person, Colour1BC, colour);
            if (Colour1BC >= 3) SetMetal(-1);
            person.ApplyShipColours(View8C.Reflections3A4);
        }
        (ColourField180.Gadget00 as EnbMovingButtonGadget)?.Forget();

        static float Within(float part) => !(part >= 0.01f) ? 0.01f : part > 0.99f ? 0.99f : part;
    }

    /// <summary>0055A550(which, 0, across, up) (RET 0x10; raw): the puller of a field goes so far, and what it moves with it.</summary>
    private void MoveInField(bool tattoo, float across, float up)
    {
        var at = tattoo ? new Vector2(Tattoo170.X, Tattoo170.Y) : Body164;
        at = new Vector2(Add(at.X, across), Add(at.Y, up));
        PutPullerAt(in tattoo ? ref HeadField16C : ref BodyField160, at);
        if (!tattoo)
        {
            SetBody(at);
            return;
        }
        (Tattoo170.X, Tattoo170.Y) = (at.X, at.Y);
        var place = new Vector3(at.X, 1f - at.Y, Tattoo170.Z);
        Person?.SetHeadMapper(MemoryMarshal.AsBytes(new ReadOnlySpan<Vector3>(in place)));

        static float Add(float to, float by)
        {
            float sum = to + by;
            if (by > 0f) return sum >= 1f ? 1f : sum;
            return sum > 0f ? sum : 0f;
        }
    }

    /// <summary>0055A060(place) (RET 8; raw): the five weights of the place, for the head and for the body.</summary>
    private void SetBody(Vector2 at)
    {
        if (Person is not { } person) return;
        Weigh(person, at);
        Pip94?.Exchange(person);
    }

    private void Weigh(EnbClientAvatarObject person, Vector2 at)
    {
        Span<float> weights = stackalloc float[5];
        EnbClientAvatarObject.WeightsOf(weights, at.X, at.Y);
        person.SetHeadWeights(weights);
        person.SetBodyWeights(weights);
        Body164 = at;
    }

    /// <summary>0055B2D0 (raw): the tattoo is another one: whether it can be moved, how large it can be; what cannot be done is not to be seen on the page of the head.</summary>
    private void LookAtTattoo()
    {
        var (movable, scale) = Person!.AvatarData.GetFacialFeature();
        MostSize17C = scale;
        if (Page88 == PageHead)
        {
            Show(in HeadField16C, movable);
            if (!movable) (Tattoo170.X, Tattoo170.Y) = (0.5f, 0.5f);
            bool grows = MostSize17C > 1f;
            Show(HeadD8[ScaleIn], grows);
            Show(HeadD8[ScaleOut], grows);
            if (!grows) Tattoo170.Z = 1f;
        }
        float size = Tattoo170.Z >= MostSize17C ? MostSize17C : Tattoo170.Z;
        Tattoo170.Z = size > 0.5f ? size : 0.5f;
        SizeTattoo(0);
    }

    /// <summary>0055B540(way) (RET 4; raw), in each frame while a button is held: 1 a thirtieth smaller, not below a half; 2 larger, up to what it can have; 0 as it is.</summary>
    private void SizeTattoo(int way)
    {
        float step = Tattoo170.Z * 0.033333335f; // 00AEF784
        if (way == 1)
        {
            float size = Tattoo170.Z - step;
            Tattoo170.Z = size > 0.5f ? size : 0.5f;
            if (Tattoo170.Z == 0.5f) HeadD8[ScaleIn]?.SetEnabled(false);
            HeadD8[ScaleOut]?.SetEnabled(true);
        }
        else if (way == 2)
        {
            float size = step + Tattoo170.Z;
            Tattoo170.Z = size >= MostSize17C ? MostSize17C : size;
            if (Tattoo170.Z == MostSize17C) HeadD8[ScaleOut]?.SetEnabled(false);
            HeadD8[ScaleIn]?.SetEnabled(true);
        }
        MoveInField(true, 0f, 0f);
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

    /// <summary>00556630(part, on) (RET 8; raw): 0: the three fields away, whatever is asked; 1 what belongs to the head, 2 to the body. A woman has no beard.</summary>
    private void ShowPart(int part, bool on)
    {
        if (Model is not { } model) return;
        if (part == 0)
        {
            Show(in ColourField180, false);
            Show(in BodyField160, false);
            Show(in HeadField16C, false);
            return;
        }
        var texts = EnbAttachedTexts.Instance!;
        var gadgets = part == 1 ? HeadD8 : Body124;
        var names = part == 1 ? s_headTexts : s_bodyTexts;
        for (int i = 0; i < gadgets.Length; i++)
        {
            Show(gadgets[i], on);
            if (names[i] is { } name) texts.Get(name, model).SetHidden(!on);
        }
        Show(in ColourField180, on);
        Show(in BodyField160, part == 2 && on);
        if (part == 2) Show(in HeadField16C, false);
        else if (IsWoman)
        {
            Show(HeadD8[BeardLeft], false);
            Show(HeadD8[BeardRight], false);
            texts.Get(s_headTexts[BeardLeft], model).SetHidden(true);
        }
    }

    private bool IsWoman => Person?.AvatarData.ReadInt32(0x18) == 1;

    /// <summary>00556B20(page) (RET 4; raw): the head and the body once are not made again; the first page is. The frame of the palette goes with it, and the eye looks from where it did at first: near for the head.</summary>
    private void ShowPage(int page)
    {
        if (Page88 == page && page is PageHead or PageBody) return;
        Page88 = page;
        if (Pip94 is not { } pip || Model is not { } model) return;
        switch (page)
        {
            case PageGender:
                ShowPart(1, false);
                ShowPart(2, false);
                ShowPart(0, true);
                ShowFrame(model, false);
                PickColour(ActionHairColour);
                break;
            case PageHead:
                ShowPart(0, false);
                ShowPart(2, false);
                ShowPart(1, true);
                LookAtTattoo();
                MoveInField(true, 0f, 0f);
                ShowFrame(model, true);
                PickColour(ActionHairColour);
                SetPalette(Palette);
                break;
            case PageBody:
                ShowPart(0, false);
                ShowPart(1, false);
                ShowPart(2, true);
                MoveInField(false, 0f, 0f);
                ShowFrame(model, true);
                PickColour(ActionBodyColour);
                SetPalette(Palette);
                break;
            default:
                return;
        }
        pip.NearDC = page == PageHead;
        pip.ResetOffset();
        pip.ResetView();
        if (pip.Object54 is not EnbClientAvatarObject person) return;
        person.F231 = (byte)(page == PageHead ? 1 : 0);
        person.F214 = 1;
    }

    private static void ShowFrame(EnbRenderObjClass model, bool on)
    {
        if (model.GetSubObjectByName("FRAME_COLOR") is not { } frame) return;
        frame.SetHidden(!on);
        frame.ReleaseRef();
    }

    /// <summary>0055B650 (by decompile): the page and the colour that are chosen go on flashing.</summary>
    private void ShowChosen()
    {
        for (int i = 0; i < 3; i++) Flash(Buttons98[i], Page88 == i, false);
        for (int i = 0; i < 7; i++) Flash(i < 3 ? HeadD8[HeadColours + i] : Body124[BodyColours + i - 3], Colour1BC == i, i is 0 or 3);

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

    private void ShowGender()
        => EnbAttachedTexts.Instance!.Get("male_fe_avatar00\0"u8, Model).SetTextWidgetText(IsWoman ? "Gender: Female\0"u8 : "Gender: Male\0"u8, 0);

    // ---- the frame ----

    /// <summary>vt+0x60 00554D60 (raw). The person moves here and in the view's own frame, as in retail.</summary>
    public override void Step()
    {
        if (Pip94 is not { } pip)
        {
            View8C.StepQuitQuestion();
            return;
        }
        StepButtons(pip);
        if (View8C.StepQuitQuestion()) Asks1C5 = false;
        bool asked = (View8C.Object34 as IEnbViewQuestion)?.Open7C ?? false;
        if (asked != Asks1C5)
        {
            Asks1C5 = asked;
            ShowPart(0, !asked);
            pip.SetEnabled(!asked);
        }
        if (Page88 == PageBody) StepField(false);
        else if (Page88 == PageHead) StepField(true);
        ShowSize();
        StepPalette();
        StepMetals();
        pip.Step();
        (pip.Object54 as EnbClientAvatarObject)?.AnimateFrame();
    }

    /// <summary>00556F80 (raw): the buttons that are held. (The one for up and down is let go only when neither is held.)</summary>
    private void StepButtons(EnbShipPip pip)
    {
        if (Held(Buttons98[TurnLeft])) pip.TurnB8.X = -TurnSpeed;
        else if (Held(Buttons98[TurnRight])) pip.TurnB8.X = TurnSpeed;
        else pip.TurnB8 = default;
        if (Held(Buttons98[PanRight])) pip.MoveC0.X = -PanSpeed;
        else if (Held(Buttons98[PanLeft])) pip.MoveC0.X = PanSpeed;
        else if (Held(Buttons98[PanUp])) pip.MoveC0.Y = -PanSpeed;
        else if (Held(Buttons98[PanDown])) pip.MoveC0.Y = PanSpeed;
        else pip.MoveC0 = default;
        if (Held(Buttons98[ZoomIn])) pip.ZoomC8 = -ZoomSpeed;
        else if (Held(Buttons98[ZoomOut])) pip.ZoomC8 = ZoomSpeed;
        else pip.ZoomC8 = 0f;
        if (Page88 != PageHead) return;
        if (Held(HeadD8[ScaleIn])) SizeTattoo(1);
        else if (Held(HeadD8[ScaleOut])) SizeTattoo(2);

        static bool Held(EnbGadget? gadget) => gadget is not null && (EnbGadget.StickyLeft == gadget || EnbGadget.StickyRight == gadget);
    }

    /// <summary>0055BFB0 (raw): what the body weighs and how tall it is, in pounds and in feet; the text is made only when it is another one.</summary>
    private void ShowSize()
    {
        if (Page88 != PageBody || Model is not { } model || Person is not { } person) return;
        int who = person.AvatarData.ReadInt32(0x18) + person.AvatarData.ReadInt32(0x10) * 2;
        if ((uint)who >= (uint)LeastWeights.Length) return; // retail reads on
        float more = MoreWeights[who];
        int pounds = unchecked((int)EnbX87.Ftol((float)((float)(more * Body164.X) + (float)(more * Body164.Y)) + LeastWeights[who]));
        int inches = unchecked((int)EnbX87.Ftol((float)(MoreHeights[who] * Body164.Y) + LeastHeights[who]));
        Span<byte> text = stackalloc byte[0x40];
        text.Clear();
        var line = new EnbCrtSnprintf(text, "%d lbs"u8);
        line.Int(pounds);
        line.End();
        Set("weight_var_fe_avatar00\0"u8, text, model);
        text.Clear();
        line = new EnbCrtSnprintf(text, "%d ft, %d inch"u8);
        line.Int(inches / 12);
        line.Int(inches % 12);
        line.End();
        Set("height_var_fe_avatar00\0"u8, text, model);

        static void Set(ReadOnlySpan<byte> name, ReadOnlySpan<byte> text, EnbRenderObjClass model)
        {
            var element = EnbAttachedTexts.Instance!.Get(name, model);
            if (!Cut(element.Text.Text).SequenceEqual(Cut(text))) element.SetTextWidgetText(text, 0);
        }

        static ReadOnlySpan<byte> Cut(ReadOnlySpan<byte> text)
        {
            int end = text.IndexOf((byte)0);
            return end < 0 ? text : text[..end];
        }
    }

    /// <summary>0055BAC0 (raw): the three metals turn, the chosen one faster: 2 against 0.3 in a second.</summary>
    private void StepMetals()
    {
        if (Page88 != PageBody) return;
        var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
        float time = EnbX87.MulU32(dx8.TextureClock - dx8.PreviousTextureClock, 0.001f);
        float slow = time * 0.3f, fast = time + time;
        for (int i = 0; i < 3; i++)
        {
            if (Body124[Metals + i] is not { Object30: { } metal } gadget) continue;
            metal.ValidateTransform();
            var at = metal.Transform;
            EnbMatrix3D.ApplyRotationC(ref at, Metal1C0 == i ? fast : slow);
            metal.SetTransform(in at);
            gadget.FollowFlashObject();
        }
    }

    // ---- what the player does ----

    /// <summary>vt+0x68 00554E80(action) (RET 4; raw): nothing while the player is asked whether to leave.</summary>
    public override bool OnAction(int action)
    {
        if (Asks1C5 || Pip94 is not { } pip || Person is not { } person) return false;
        var mirror = View8C.Reflections3A4;
        switch (action)
        {
            case ActionGender:
                ChangeGender();
                ShowPage(PageGender);
                Click();
                return true;
            case ActionHead:
            case ActionBody:
                ShowPage(action - 1);
                ShowChosen();
                Click();
                View8C.StopSpeech();
                if (action == ActionHead) Narrate("AvatarCreationHead\0"u8, "1492_00_351se.mp3\0"u8, "1492_00_352se.mp3\0"u8, "1492_00_353se.mp3\0"u8);
                else Narrate("AvatarCreationBody\0"u8, "1492_00_355se.mp3\0"u8, "1492_00_356se.mp3\0"u8, "1492_00_357se.mp3\0"u8);
                return true;
            case ActionRandom:
                TakeChance();
                pip.Exchange(person);
                Click();
                return true;
            case ActionTurn:
                pip.ResetView();
                break;
            case ActionPan:
                pip.ResetOffset();
                break;
            case ActionContinue:
                KeepLooks();
                View8C.DropPerson();
                View8C.StopPlay(1);
                View8C.Marked1CC[1] = true;
                Task90.GoNext();
                Click();
                View8C.StopSpeech();
                return true;
            case ActionBack:
                View8C.DropPerson();
                View8C.StopPlay(1);
                View8C.StopPlay(4);
                View8C.DropNarrator();
                View8C.Marked1CC[1] = true;
                Task90.GoBack();
                Click();
                View8C.StopSpeech();
                return true;
            case ActionHair:
            case ActionHair + 1:
                // 00559010: a woman is not bald.
                int hair = Turn(ref Hair2E0, action != ActionHair);
                if (hair == 0 && IsWoman) hair = Turn(ref Hair2E0, action != ActionHair);
                person.SetHair(hair, true);
                Changed(person, mirror);
                break;
            case ActionBeard:
            case ActionBeard + 1:
                person.SetBeard(Turn(ref Beards2E4, action != ActionBeard), true); // 005591E0
                Changed(person, mirror);
                break;
            case ActionHeadShape:
            case ActionHeadShape + 1:
                person.BuildHead((sbyte)Turn(ref Heads2DC, action != ActionHeadShape));
                Changed(person, mirror);
                break;
            case ActionFace:
            case ActionFace + 1:
                person.SetFaceTexture((sbyte)Turn(ref Faces2E8, action != ActionFace));
                pip.Exchange(person);
                break;
            case ActionTattoo:
            case ActionTattoo + 1:
                person.SetTattooAndRefreshHeadResources((sbyte)Turn(ref Tattoos2EC, action != ActionTattoo));
                LookAtTattoo();
                pip.Exchange(person);
                break;
            case ActionGoggles:
            case ActionGoggles + 1:
                person.SetGoggles(Turn(ref Goggles2F0, action != ActionGoggles), true);
                EnbWW3D.MeshRenderer!.Invalidate();
                Changed(person, mirror);
                break;
            case ActionEars:
            case ActionEars + 1:
                person.SetEars(Turn(ref Ears2F4, action != ActionEars), true);
                EnbWW3D.MeshRenderer!.Invalidate();
                Changed(person, mirror);
                break;
            case ActionHairColour:
            case ActionEyeColour:
            case ActionSkinColour:
                SetPalette(action == ActionSkinColour ? SkinPalette : Palette);
                PickColour(action);
                break;
            case ActionShirt:
            case ActionShirt + 1:
            case ActionTrousers:
            case ActionTrousers + 1:
                Dress(person, action);
                Changed(person, mirror);
                break;
            case >= ActionBodyColour and < ActionBodyColour + 4:
                PickColour(action);
                break;
            case ActionTaller:
                MoveInField(false, 0f, 0.05f);
                break;
            case ActionSmaller:
                MoveInField(false, 0f, -0.05f);
                break;
            case ActionThinner:
                MoveInField(false, -0.05f, 0f);
                break;
            case ActionHeavier:
                MoveInField(false, 0.05f, 0f);
                break;
            case >= ActionMetal and < ActionMetal + 3:
                SetMetal(action - ActionMetal);
                break;
            case ActionQuit:
                View8C.AskToQuit();
                Asks1C5 = true;
                View8C.StopSpeech();
                Click();
                return true;
            default:
                return false;
        }
        EnbRslSoundSystem.LoadAudioResource("ButtonClick02.wav"u8, 2);
        return true;
    }

    private static void Click() => EnbRslSoundSystem.LoadAudioResource("Login_Mouse_Click"u8, 2);

    private void Changed(EnbClientAvatarObject person, EnbEnvironmentMap? mirror)
    {
        person.ApplyShipColours(mirror);
        Pip94!.Exchange(person);
    }

    /// <summary>00558D30 and 00558EA0 (raw): the next of three shirts or trousers, or the one before.</summary>
    private static void Dress(EnbClientAvatarObject person, int action)
    {
        int shirt = (sbyte)person.AvatarData.Bytes[0x11A - 0xF8], trousers = (sbyte)person.AvatarData.Bytes[0x11B - 0xF8];
        if (action < ActionTrousers) shirt = Other(shirt, action == ActionShirt);
        else trousers = Other(trousers, action == ActionTrousers);
        person.BuildBody((sbyte)shirt, (sbyte)trousers, 1);

        static int Other(int kind, bool before) => !before ? (kind + 1) % 3 : kind - 1 < 0 ? 2 : kind - 1;
    }

    private void Narrate(ReadOnlySpan<byte> cue, ReadOnlySpan<byte> first, ReadOnlySpan<byte> second, ReadOnlySpan<byte> third)
    {
        var tutorial = EnbTutorialManager.Current!;
        if (tutorial.HasBeenPlayed(cue)) return;
        View8C.Say(first);
        View8C.Say(second);
        View8C.Say(third);
        tutorial.MarkPlayed(cue);
    }

    /// <summary>0067C200, 0067C2E0, 0067C340: the places the view kept for this gender.</summary>
    private void TakePlaces()
    {
        int gender = Person!.AvatarData.ReadInt32(0x18);
        View8C.GetPalettes(Places184, gender);
        Body164 = View8C.BodyPlaces4A0[gender];
        Tattoo170 = View8C.TattooPlaces4B0[gender];
    }

    private void KeepPlaces(int gender)
    {
        View8C.SetPalettes(Places184, gender);
        View8C.BodyPlaces4A0[gender] = Body164;
        View8C.TattooPlaces4B0[gender] = Tattoo170;
    }

    /// <summary>00559350 (raw), with 005594B0: the view keeps the looks and the places.</summary>
    private void KeepLooks()
    {
        var data = Person!.AvatarData;
        EnbClientAvatarData.CopyInto(data, View8C.Looks88);
        KeepPlaces(data.ReadInt32(0x18));
    }

    /// <summary>005582A0 (raw): a man for the woman or the other way: the one that was made before, or a new one of this class. The one that goes is kept.</summary>
    private void ChangeGender()
    {
        var view = View8C;
        var goes = EnbClientAvatarData.Copy(Person!.AvatarData);
        KeepPlaces(goes.ReadInt32(0x18));
        var comes = Other1CC;
        bool fresh = comes is null;
        if (comes is null)
        {
            comes = EnbClientAvatarData.Copy(goes);
            System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(comes.Bytes.AsSpan(0x18), goes.ReadInt32(0x18) == 0 ? 1 : 0);
        }
        view.DropPerson();
        view.ShowPerson(comes, fresh);
        ShowGender();
        MakeChoices();
        if (fresh)
        {
            TakeFirstColours();
            Body164 = new Vector2(0.5f);
            Tattoo170 = new Vector3(0.5f, 0.5f, 1f);
        }
        else TakePlaces();
        comes.Release();
        Other1CC = goes;
        KeepLooks();
        var person = Person!;
        person.F232 = 1;
        Changed(person, view.Reflections3A4);
        view.StopSpeech();
        view.Say(IsWoman ? "1492_00_350se.mp3\0"u8 : "1492_00_349se.mp3\0"u8);
    }

    /// <summary>00557290 (raw): chance: the head, the body, or on the first page both.</summary>
    private void TakeChance()
    {
        var person = Person!;
        ref var random = ref EnbGameRandom.Bdbb84;
        if (Page88 is PageGender or PageHead)
        {
            person.BuildHead((sbyte)random.Pick(0, Heads2DC.Count20));
            person.SetHair(random.Pick(IsWoman ? 1 : 0, Hair2E0.Count20), true);
            person.SetBeard(IsWoman ? 0 : random.Pick(0, Beards2E4.Count20), true);
            person.SetGoggles(random.Pick(0, Goggles2F0.Count20), true);
            person.SetEars(random.Pick(0, Ears2F4.Count20), true);
            SetPalette(SkinPalette);
            TakeColour(2, false);
            SetPalette(Palette);
            TakeColour(0, false);
            TakeColour(1, false);
            person.SetFaceTexture((sbyte)random.Pick(0, Faces2E8.Count20));
            TakeAnyTattoo(person);
            MoveInField(true, 0f, 0f);
        }
        if (Page88 is PageGender or PageBody)
        {
            int shirt = random.Pick(0, 2), trousers = random.Pick(0, 2);
            person.BuildBody((sbyte)shirt, (sbyte)trousers, 1);
            SetPalette(Palette);
            for (int i = 3; i < 7; i++) TakeColour(i, false);
            float x = AnyPart(), y = AnyPart(); // 00558060
            Weigh(person, new Vector2(x, y));
            MoveInField(false, 0f, 0f);
        }
        KeepLooks();
        person.ApplyShipColours(View8C.Reflections3A4);
        SetPalette(Colour1BC == 2 ? SkinPalette : Palette);
    }

    /// <summary>RandomizeAvatarTattooAndColors 00558170 (raw): any tattoo at any place; the third stays where it is.</summary>
    private void TakeAnyTattoo(EnbClientAvatarObject person)
    {
        ref var random = ref EnbGameRandom.Bdbb84;
        int tattoo = random.Pick(0, Tattoos2EC.Count20);
        person.SetTattooAndRefreshHeadResources((sbyte)tattoo);
        LookAtTattoo();
        if (tattoo == 3) Tattoo170 = new Vector3(0.5f, 0.5f, 1f);
        else
        {
            Tattoo170.X = AnyPart();
            Tattoo170.Y = AnyPart();
            Tattoo170.Z = random.Pick(5, unchecked((int)EnbX87.Ftol(MostSize17C * 10f))) * 0.1f;
        }
        SizeTattoo(0);
    }

    /// <summary>0055C280(event, gadget) (RET 8), on the interface's map with the key 0: a sound when the mouse comes onto one of the pages, the chance, the way on or the way back. (No gadget: reported, 00B76BEC,
    /// line 0x8A3.)</summary>
    private void OnFlash(ref EnbFlashingGadgetEvent e)
    {
        if (e.Gadget is not { } gadget)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B76BEC, File, 0x8A3);
            return;
        }
        if (!gadget.Flash20.Present || (gadget.Flags2C & 4) == 0) return;
        int i = Array.IndexOf(Buttons98, gadget as EnbUiButtonGadget);
        if (i is >= 0 and <= Random or Confirm or Exit) EnbRslSoundSystem.LoadAudioResource("Login_Mouse_Over_Buttons"u8, 2);
    }
}
