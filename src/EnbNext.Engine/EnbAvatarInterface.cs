using System.Numerics;
using EnbNext.Engine.Packets;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>What the screen of the characters has of the login task (tsk_login.cpp). A slot is 0 to 4.</summary>
public unsafe interface IEnbAvatarTask : IEnbCharacterViewTask
{
    /// <summary>+0x1D: a list of characters has come.</summary>
    bool Answered1D { get; set; }
    /// <summary>+0x1080: the slot that is chosen, deleted or filled.</summary>
    int Slot1080 { get; set; }
    /// <summary>+0x98 + the slot times 0x90: the character's number (8 bytes) is not 0.</summary>
    bool HasCharacter(int slot);
    /// <summary>+0x90 + the slot times 0x90: the number of its galaxy; below 0 it lives in none yet.</summary>
    int GalaxyOf(int slot);
    /// <summary>+0xB0, +0xB4 and +0xB8, together.</summary>
    int LevelOf(int slot);
    /// <summary>+0xBC: where it is; empty: not known.</summary>
    ReadOnlySpan<byte> LocationOf(int slot);
    /// <summary>+0x350 + the slot times 0x10C.</summary>
    EnbClientAvatarData LooksOf(int slot);
    /// <summary>+0x88C + the slot times 0x160.</summary>
    EnbShipData* ShipOf(int slot);
    /// <summary>+0xF70: the servers, a std::list by its own node.</summary>
    EnbGlobalServerNode* Servers { get; }
    /// <summary>vt+0x50: the character of the slot is deleted.</summary>
    void Delete();
    /// <summary>vt+0x5C: into the game with it.</summary>
    void Enter();
    /// <summary>vt+0x54: the screen after this one.</summary>
    void GoNext();
    /// <summary>vt+0x58: the one before.</summary>
    void GoBack();
    /// <summary>As <see cref="IEnbShardTask.TutorialCompleted"/> (006AD3E0).</summary>
    bool TutorialCompleted { get; set; }
}

/// <summary>The characters of the account in their room (0x124 bytes, vtable 00AEFB20; ui_avsel.cpp 0055C650..0055F6D0), a window on <see cref="EnbCharacterView"/>: five places, each with a character that
/// stands there or free for a new one; the camera goes to the one that is chosen, who can enter the game or be deleted. Type: base +0x84, +0x124. <para>Left out: the referral of a friend, which was EA's
/// (click_me, 0055F760, 0055FBB0, +0x108 to +0x120, the action 0x11): its parts are hidden, as retail hides them when the account cannot have it (0055FE50). Not called: 0055E2E0.</para></summary>
public sealed unsafe class EnbAvatarInterface : EnbInterfaceWindow
{
    public const int Slots = 5;
    /// <summary>What a button does: 1 to 5 and, on the characters themselves, 11 to 15 choose a slot.</summary>
    public const int ActionDelete = 6, ActionContinue = 7, ActionCancel = 8, ActionQuit = 10, ActionPerson = 11;
    private const int Delete = 5, Continue = 6;
    private const float Dimmed = 0.33f;

    private static ReadOnlySpan<byte> LayoutFile => "FA_FE12A.ini\0"u8;

    /// <summary>00B7B8E0.</summary>
    private static readonly string[] s_buttons = ["name00", "name01", "name02", "name03", "name04", "delete", "continue", "cancel"];
    /// <summary>"DUDE%02d": the places of the room.</summary>
    private static readonly string[] s_places = ["DUDE00", "DUDE01", "DUDE02", "DUDE03", "DUDE04"];
    /// <summary>"FE01C.FE01C-%d" with the slot and 5: the camera's way to it.</summary>
    private static readonly string[] s_ways = ["FE01C.FE01C-5", "FE01C.FE01C-6", "FE01C.FE01C-7", "FE01C.FE01C-8", "FE01C.FE01C-9"];
    private const string InAndOut = "FE01C.FE01C-1", Overview = "FE01C.FE01C-10";

    private static readonly byte[] s_normal = "/normal\0"u8.ToArray(), s_no = "/angry please no\0"u8.ToArray(), s_pay = "you'll pay for this\0"u8.ToArray(), s_yeah = "/happy yeah\0"u8.ToArray(),
        s_service = "/happy at your service\0"u8.ToArray();

    /// <summary>00B7B904: the texts of the buttons.</summary>
    private static ReadOnlySpan<byte> ButtonText(int button) => button switch
    {
        0 => "fe12_Name_00\0"u8,
        1 => "fe12_Name_01\0"u8,
        2 => "fe12_Name_02\0"u8,
        3 => "fe12_Name_03\0"u8,
        4 => "fe12_Name_04\0"u8,
        Delete => "fe12_Delete\0"u8,
        Continue => "fe12_confirm\0"u8,
        _ => "fe12_exit\0"u8,
    };

    /// <summary>00B7B928.</summary>
    private static ReadOnlySpan<byte> RaceText(int race) => race switch
    {
        0 => "Race: Terran\0"u8,
        1 => "Race: Jenquai\0"u8,
        2 => "Race: Progen\0"u8,
        _ => "\0"u8, // retail reads on
    };

    /// <summary>00B7B934, by the race times 3 and the profession: all nine classes have theirs.</summary>
    private static ReadOnlySpan<byte> ClassText(int kind) => kind switch
    {
        0 => "Class: Enforcer\0"u8,
        1 => "Class: Tradesman\0"u8,
        2 => "Class: Scout\0"u8,
        3 => "Class: Defender\0"u8,
        4 => "Class: Seeker\0"u8,
        5 => "Class: Explorer\0"u8,
        6 => "Class: Warrior\0"u8,
        7 => "Class: Privateer\0"u8,
        8 => "Class: Sentinel\0"u8,
        _ => "\0"u8,
    };

    private static readonly EnbSignalHandler<EnbFlashingGadgetEvent> s_onFlash =
        static (object target, ref EnbFlashingGadgetEvent e, nuint key, object? sender) => OnFlash(ref e);

    /// <summary>+0x84.</summary>
    public readonly EnbCharacterView View84;
    /// <summary>+0x88.</summary>
    public readonly IEnbAvatarTask Task88;
    /// <summary>+0x8C: where the way out leads: 7 on, 8 back, 0 no way out.</summary>
    public int WayOut8C;
    /// <summary>+0x90: the slot that is chosen, -1 none.</summary>
    public int Chosen90 = -1;
    /// <summary>+0x94: the camera goes back from a character; +0x95: it goes to one; +0x96: it is there; +0x97: the player is asked whether to delete it; +0x98: a free place was chosen from there.</summary>
    public bool Returns94, Goes95, Close96, AsksDelete97, Fresh98;
    /// <summary>+0x9C.</summary>
    public readonly EnbUiButtonGadget?[] Buttons9C = new EnbUiButtonGadget?[8];
    /// <summary>+0xBC: the characters; +0xD0: the gadgets on them; +0xE4: who is there.</summary>
    public readonly EnbClientAvatarObject?[] PeopleBC = new EnbClientAvatarObject?[Slots];
    public readonly EnbUiButtonGadget?[] GadgetsD0 = new EnbUiButtonGadget?[Slots];
    public readonly bool[] ThereE4 = new bool[Slots];
    /// <summary>+0xEC: the time until the deleted one is gone; +0xF0: the time in which nothing can be done, until the new list and after it; +0xF4: the slot that is deleted, -1 none.</summary>
    public float DeletesInEC, RestsF0;
    public int DeletedF4 = -1;
    /// <summary>+0xF9: a question or a way of the camera: the window waits; +0xFC: it comes in; +0xFD: it goes. (+0xF8, +0xFA and +0xFB are never set.)</summary>
    public bool WaitsF9, ComesFC, GoesFD;
    /// <summary>+0x100: the character the mouse is on, -1 none.</summary>
    public int Under100 = -1;

    /// <summary>0055C650(view, layer) (RET 8; raw).</summary>
    public EnbAvatarInterface(EnbCharacterView view, IEnbSceneClass? scene, IEnbAvatarTask task) : base(view, scene, 0x124)
    {
        View84 = view;
        Task88 = task;
        var layer = new EnbRenderLayer();
        layer.SetScene(scene);
        layer.SetCamera(view.GetUiCamera());
        var sort = new EnbLocalInterfaceSort(this);
        try { Make(in layer); }
        finally
        {
            sort.Close();
            layer.Release();
        }
    }

    private void Make(in EnbRenderLayer layer)
    {
        var view = View84;
        view.DropMarkedModels();
        view.StopPlay(0);
        view.SetModel(0, "FE12A");
        view.SetModel(1, "FE01C");
        view.SetModel(2, "FE_ROOM");
        view.SetRoomLights(1);
        view.SetCamera(Vector3.Zero, new Vector3(0f, -90f, -90f), 45f);
        view.Camera68!.SetClipPlanes(1f, 500f);
        EnbInterfaceLayoutMap.Instance!.Load(EnbGameFiles.Factory, LayoutFile);
        // Not as in retail, which goes on without the model and ends: SetModel has told it, the window stays empty.
        if (view.Models1B8[0] is { } model)
        {
            var texts = EnbAttachedTexts.Instance!;
            texts.Add(model);
            for (int i = 0; i < s_buttons.Length; i++)
            {
                if (model.GetSubObjectByName(s_buttons[i]) is not { } part) continue; // retail does not ask
                EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(part, false);
                Buttons9C[i] = new EnbUiButtonGadget(part, in layer, 0x55, EnbButtonGadget.DimsHeld | EnbButtonGadget.DimsOff);
                Gadgets64.Add(Buttons9C[i], i + 1, View48, true, true);
                part.ReleaseRef();
            }
            // 0055FE50(0) (by decompile).
            if (model.GetSubObjectByName("click_me") is { } referral)
            {
                referral.SetHidden(true);
                referral.ReleaseRef();
            }
            texts.Get("fe12_ReferralText\0"u8, model).SetHidden(true);
            texts.Get("fe12_ReferralButton\0"u8, model).SetHidden(true);
        }
        AddKey(0x1B, ActionQuit);
        AddKey(0xD, ActionContinue);
        ShowPeople(true);
        if (view.SetPlay(1, InAndOut)) view.PlayOnce(1, false);
        ComesFC = true;
        Dim();
        var assets = EnbW3DAssetManager.Instance!;
        view.Reflections3A4?.BuildReflectionTextures(assets.Dx8!, assets, 100001, 1);
        EnbSignalMap.Interface.Connect(0, this, s_onFlash);
    }

    private void AddKey(ushort key, int action)
    {
        var e = new EnbInputEvent { Key = key };
        Keys4C.Add(in e, action);
    }

    /// <summary>vt+0 0055CC90 -> 0055CCC0 (by decompile). The room and its way (models 1 and 2) stay for the next screen unless they are marked.</summary>
    protected override void Destruct()
    {
        CloseBase();
        foreach (ref var button in Buttons9C.AsSpan())
        {
            if (button is null) continue;
            EnbGadget.Destroy(button);
            button = null;
        }
        for (int i = 0; i < Slots; i++) DropPerson(i);
        EnbAttachedTexts.Instance!.Remove(View84.Models1B8[0]);
        EnbInterfaceLayoutMap.Instance!.Release(EnbGameFiles.Factory, LayoutFile);
        View84.DropModel(0);
        EnbSignalMap.Interface.Disconnect(0, this, s_onFlash);
        base.Destruct();
    }

    private void DropPerson(int slot)
    {
        if (GadgetsD0[slot] is { } gadget)
        {
            Gadgets64.Remove(gadget);
            EnbGadget.Destroy(gadget);
            GadgetsD0[slot] = null;
        }
        if (PeopleBC[slot] is not { } person) return;
        person.RemoveFromScene();
        person.ReleaseRef();
        PeopleBC[slot] = null;
    }

    // ---- the characters ----

    /// <summary>0055E370(first) (RET 4; by decompile): who is not there yet is made and stands on its place, with a gadget to click on; a free place says so. A window that is open closes for it.</summary>
    private void ShowPeople(bool first)
    {
        EnbWW3D.MeshRenderer!.Invalidate();
        if (!first) CloseBase();
        var layer = new EnbRenderLayer();
        layer.SetScene(View84.Scene6C);
        layer.SetCamera(View84.Camera68);
        for (int i = 0; i < Slots; i++)
        {
            if (ThereE4[i]) continue;
            DropPerson(i);
            if (!Task88.HasCharacter(i))
            {
                ShowName(i);
                continue;
            }
            ThereE4[i] = true;
            ShowName(i);
            var person = new EnbClientAvatarObject(EnbClientAvatarData.Copy(Task88.LooksOf(i)), 1, 0, View84.Reflections3A4);
            PeopleBC[i] = person;
            View84.Models1B8[1]?.AddSubObjectToBone(person, s_places[i]); // retail does not ask
            person.SetF204(1);
            var gadget = new EnbUiButtonGadget(person.F2BC, in layer, 0x55, 0);
            GadgetsD0[i] = gadget;
            gadget.Flags2C |= 0x400;
            gadget.SetLastSortGroup(true);
            Gadgets64.Add(gadget, ActionPerson + i, View48, true, true);
        }
        layer.Release();
        if (!first) OpenBase();
    }

    /// <summary>The text of a slot: the name (004C1020: the first, and the second after a space), or "New Character"; that of the chosen one in its other colour.</summary>
    private void ShowName(int slot)
    {
        if (View84.Models1B8[0] is not { } model) return;
        var text = EnbAttachedTexts.Instance!.Get(ButtonText(slot), model);
        if (!ThereE4[slot]) text.SetTextWidgetText("New Character\0"u8, 0);
        else
        {
            Span<byte> name = stackalloc byte[0x2A];
            name.Clear();
            var looks = Task88.LooksOf(slot).Bytes;
            int length = Put(looks.AsSpan(0xD4, 0x14), name);
            if (looks[0xE8] != 0)
            {
                name[length++] = (byte)' ';
                Put(looks.AsSpan(0xE8, 0x14), name[length..]);
            }
            text.SetTextWidgetText(name, 0);
        }
        text.SetActiveColour(slot == Chosen90);

        static int Put(ReadOnlySpan<byte> from, Span<byte> to)
        {
            int end = from.IndexOf((byte)0);
            if (end >= 0) from = from[..end];
            from.CopyTo(to);
            return from.Length;
        }
    }

    private void Say(int slot, byte[] words, bool now)
    {
        if ((uint)slot < Slots) PeopleBC[slot]?.Say(words, now, false); // retail does not ask
    }

    /// <summary>0055E8E0 (by decompile): another slot is chosen: the camera goes to who is there, from another one first back; a free place leads to the next screen.</summary>
    private void Choose()
    {
        MakeReady();
        for (int i = 0; i < Slots; i++)
        {
            if (i == Chosen90)
            {
                if (ThereE4[i])
                {
                    if (Close96) GoBackFrom();
                    else GoTo();
                }
                else
                {
                    WayOut8C = ActionContinue;
                    Task88.Slot1080 = i;
                    if (Close96)
                    {
                        Fresh98 = true;
                        GoBackFrom();
                    }
                    else Leave();
                }
            }
            ShowName(i);
        }
    }

    /// <summary>vt+0x88 0055EBD0 (by decompile): the camera goes to the one that is chosen, and what is known of it slides in.</summary>
    private void GoTo()
    {
        if ((uint)Chosen90 >= Slots || !ThereE4[Chosen90]) return;
        if (View84.SetPlay(1, s_ways[Chosen90]))
        {
            View84.PlayOnce(1, false);
            Goes95 = true;
            Dim();
            WaitsF9 = true;
            View84.SetPlay(0, "FE12A.FE12A-1");
            View84.PlayOnce(0, false);
        }
        ShowPerson();
    }

    /// <summary>vt+0x8C 0055ECB0 (by decompile): the same way back.</summary>
    private void GoBackFrom()
    {
        if (View84.Plays1D4[1].Animation is null) return;
        View84.PlayOnce(1, true);
        Returns94 = true;
        Close96 = false;
        Dim();
        WaitsF9 = true;
        View84.PlayOnce(0, true);
    }

    // The way in, backwards.
    private void Leave()
    {
        if (View84.SetPlay(1, InAndOut)) View84.PlayOnce(1, true);
        GoesFD = true;
        Dim();
    }

    /// <summary>0055F140 (raw): race, class, level, place and galaxy of the one that is chosen; the galaxy with how full it is (its load by nine tenths of its room), empty when it is in no list.
    /// (Retail goes over a copy of the list.)</summary>
    private void ShowPerson()
    {
        if ((uint)Chosen90 >= Slots || !ThereE4[Chosen90] || View84.Models1B8[0] is not { } model) return;
        var texts = EnbAttachedTexts.Instance!;
        int race = PeopleBC[Chosen90]!.AvatarData.ReadInt32(0x10), profession = PeopleBC[Chosen90]!.AvatarData.ReadInt32(0x14);
        texts.Get("fe12_Race_Title\0"u8, model).SetTextWidgetText(RaceText(race), 0);
        texts.Get("fe12_Prof_Title\0"u8, model).SetTextWidgetText((uint)race > 2 || (uint)profession > 2 ? "\0"u8 : ClassText(race * 3 + profession), 0);
        Span<byte> text = stackalloc byte[0x79];
        text.Clear();
        var level = new EnbCrtSnprintf(text[..0x28], "Level: %d"u8);
        level.Int(Task88.LevelOf(Chosen90));
        level.End();
        texts.Get("fe12_Level_Title\0"u8, model).SetTextWidgetText(text, 0);
        text.Clear();
        var location = Task88.LocationOf(Chosen90);
        if (!location.IsEmpty && location[0] != 0)
        {
            var line = new EnbCrtSnprintf(text[..0x78], "Location: %s"u8);
            line.Str(location);
            line.End();
        }
        texts.Peek(model)?.SetLines("WRAP_fe12_Location_Title\0"u8, text);

        var title = texts.Get("fe12_Server_Title\0"u8, model);
        title.SetTextWidgetText("\0"u8, 0);
        int galaxy = Task88.GalaxyOf(Chosen90);
        var head = Task88.Servers;
        for (var node = head == null ? null : head->Next; node != head; node = node->Next)
        {
            if (node->Server.Field48 != galaxy || node->Server.Name[0] == 0) continue;
            float room = (float)((uint)node->Server.Field58 * (double)0.9f);
            if (room == 0f) room = 1f;
            float percent = (float)((uint)node->Server.Field54 / (double)room) * 100f;
            var name = new ReadOnlySpan<byte>(node->Server.Name, 0x40);
            text.Clear();
            bool full = !(percent < 100f);
            var line = new EnbCrtSnprintf(text[..0x68], full ? "Galaxy: %s (FULL)"u8 : "Galaxy: %s (%.0f%% full)"u8);
            line.Str(name);
            if (!full) line.Float(percent);
            line.End();
            title.SetTextWidgetText(text, 0);
        }
    }

    // ---- the frame ----

    /// <summary>vt+0x60 0055CEA0 (by decompile): the mouse, the screen, then the two times: when the rest is over the window can be used again; a deleted character is hidden for the last 0.7 seconds of its
    /// 3.2, then the task deletes it and the window waits for the new list, 30 seconds at most.</summary>
    public override void Step()
    {
        StepMouse();
        StepScreen();
        var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
        float time = EnbX87.MulU32(dx8.TextureClock - dx8.PreviousTextureClock, 0.001f);
        if (RestsF0 > 0f)
        {
            RestsF0 -= time;
            if (RestsF0 < 0f)
            {
                RestsF0 = 0f;
                if (!WaitsF9) MakeReady();
            }
        }
        if (!(DeletesInEC > 0f)) return;
        DeletesInEC -= time;
        if (DeletesInEC >= 0f)
        {
            if (DeletesInEC < 0.7f && DeletedF4 >= 0 && PeopleBC[DeletedF4] is { } person && !person.IsBodyHidden()) person.SetBodyHidden(true);
        }
        else
        {
            DeletesInEC = 0f;
            if (DeletedF4 >= 0)
            {
                DeleteNow();
                RestsF0 = 30f;
            }
        }
        Dim();
    }

    private void DeleteNow()
    {
        Task88.Slot1080 = DeletedF4;
        Task88.Delete();
        DeletedF4 = -1;
    }

    /// <summary>0055E070 (raw): the character under the mouse, unless it is the chosen one or the mouse is in the lowest part of the screen, shines in its own colours (00496490), with a sound when it is
    /// another one than before; the others do not.</summary>
    private void StepMouse()
    {
        int under = -1;
        if (!WaitsF9 && !ComesFC && !GoesFD && DeletedF4 == -1 && RestsF0 == 0f && !Goes95 && !Returns94)
        {
            EnbInputHandlers.GetMousePosition(out float x, out float y);
            for (int i = 0; i < Slots; i++)
                if (GadgetsD0[i] is { } gadget && gadget.HitTest(x, y) && Chosen90 != i && y < 0.85f) under = i; // the last one, as in retail
        }
        for (int i = 0; i < Slots; i++)
        {
            if (GadgetsD0[i] is not { } gadget) continue;
            if (i == under) EnbEffectMaterials.SetEmissiveFromDiffuse(gadget.Object30, false);
            else EnbEffectMaterials.SetEmissiveRecursive(gadget.Object30, 0f, 0f, 0f);
        }
        if (Under100 == under) return;
        Under100 = under;
        if (under >= 0) EnbRslSoundSystem.LoadAudioResource("Avatar_Highlight"u8, 2);
    }

    // The way of the camera is through; one that has no animation is (retail waits for good).
    private bool IsThrough() => View84.Plays1D4[1].Animation is null || View84.TakeEnded(1);

    /// <summary>0055D9C0 (raw from 0055DAC6 on; what is before it is the referral): the characters move; the camera has come to one, who says so; it is back: to the next one, out, or nowhere; a new list;
    /// the window is there; it is gone: on or back; the two questions.</summary>
    private void StepScreen()
    {
        if (Goes95 || Returns94) Dim();
        foreach (var person in PeopleBC) person?.AnimateFrame();
        if (Goes95 && IsThrough())
        {
            Goes95 = false;
            Close96 = true;
            Say(Chosen90, s_service, true);
            MakeReady();
        }
        if (Returns94 && IsThrough())
        {
            Returns94 = false;
            if (View84.SetPlay(1, Overview)) View84.PlayLooped(1);
            if (Chosen90 < 0)
            {
                MakeReady();
                Choose();
            }
            else if (WayOut8C is ActionContinue or ActionCancel) Leave();
            else if (ThereE4[Chosen90])
            {
                GoTo();
                Dim();
            }
            else if (Fresh98)
            {
                WayOut8C = ActionContinue;
                Leave();
            }
            else
            {
                Chosen90 = -1;
                WayOut8C = 0;
                MakeReady();
            }
        }
        if (Task88.Answered1D)
        {
            ShowPeople(false);
            Task88.Answered1D = false;
            Dim();
            RestsF0 = 3f;
        }
        if (ComesFC && IsThrough())
        {
            ComesFC = false;
            MakeReady();
            if (View84.SetPlay(1, Overview)) View84.PlayLooped(1);
        }
        if (GoesFD && IsThrough())
        {
            GoesFD = false; // retail comes here once, for the model tells its end once
            View84.StopPlay(1);
            View84.Marked1CC[1] = true;
            View84.Marked1CC[2] = true;
            if (DeletedF4 > -1) DeleteNow();
            if (WayOut8C == ActionContinue) Task88.GoNext();
            else Task88.GoBack();
        }
        if (View84.StepQuitQuestion())
        {
            WaitsF9 = false;
            if (!Goes95 && !Returns94) MakeReady();
        }
        var question = View84.Object34 as IEnbViewQuestion;
        if (AsksDelete97 && question?.TakeAnswer("YES_NO\0"u8) is { } answer and not 0)
        {
            question.Close();
            WaitsF9 = false;
            AsksDelete97 = false;
            if (answer == 1)
            {
                ThereE4[Chosen90] = false;
                Say(Chosen90, s_pay, true);
                PeopleBC[Chosen90]?.Beam(1);
                DeletesInEC = 3.2f;
                DeletedF4 = Chosen90;
                GoBackFrom();
            }
            else
            {
                Say(Chosen90, s_yeah, true);
                MakeReady();
            }
        }
        if (question is { Open7C: true })
        {
            if (WaitsF9) return;
            WaitsF9 = true;
            Dim();
        }
        else if (WaitsF9)
        {
            WaitsF9 = false;
            if (!Goes95 && !Returns94) MakeReady();
            if (WayOut8C == ActionContinue) WayOut8C = 0;
        }
    }

    // ---- what the player does ----

    /// <summary>vt+0x68 0055D060(action) (RET 4; raw): nothing while a character is deleted, the list is new, the window comes, waits or goes, or the camera is on its way.</summary>
    public override bool OnAction(int action)
    {
        if (DeletedF4 > -1 || RestsF0 != 0f)
        {
            Dim();
            return true;
        }
        if (WaitsF9 || ComesFC || GoesFD || Goes95 || Returns94) return false;
        switch (action)
        {
            case >= 1 and <= Slots:
                ChooseSlot(action - 1);
                return true;
            case >= ActionPerson and < ActionPerson + Slots:
                ChooseSlot(action - ActionPerson);
                return true;
            case ActionDelete:
                EnbRslSoundSystem.LoadAudioResource("Avatar_Delete_Character"u8, 2);
                if (Chosen90 < 0) return true;
                Say(Chosen90, s_no, true);
                (View84.Object34 as IEnbViewQuestion)?.Ask("YES_NO\0"u8, "Confirm deletion of the character?\0"u8, 0x140);
                AsksDelete97 = true;
                WaitsF9 = true;
                Dim();
                return true;
            case ActionContinue:
                EnbRslSoundSystem.LoadAudioResource("Login_Mouse_Click"u8, 2);
                if (Chosen90 >= 0) GoOn();
                return true;
            case ActionCancel:
                EnbRslSoundSystem.LoadAudioResource("Login_Mouse_Click"u8, 2);
                if (Close96)
                {
                    Say(Chosen90, s_normal, false);
                    Chosen90 = -1;
                    GoBackFrom();
                    return true;
                }
                WayOut8C = ActionCancel;
                Leave();
                return true;
            case ActionQuit:
                EnbRslSoundSystem.LoadAudioResource("Login_Mouse_Click"u8, 2);
                View84.AskToQuit();
                WaitsF9 = true;
                Dim();
                return true;
            default:
                return false;
        }
    }

    private void ChooseSlot(int slot)
    {
        EnbRslSoundSystem.LoadAudioResource("ButtonClick02.wav"u8, 2);
        if (Close96) Say(Chosen90, s_normal, false);
        int before = Chosen90;
        Chosen90 = slot;
        MakeReady();
        if (slot != before) Choose();
    }

    /// <summary>0055D27B..0055D397 (raw): a character that lives in a galaxy enters the game; one that has none yet takes its looks and its ship along to the next screen; so does a free place.</summary>
    private void GoOn()
    {
        WayOut8C = ActionContinue;
        int slot = Chosen90;
        Task88.Slot1080 = slot;
        if (!ThereE4[slot])
        {
            Leave();
            return;
        }
        if (Task88.HasCharacter(slot) && Task88.GalaxyOf(slot) >= 0)
        {
            Task88.TutorialCompleted = true;
            Task88.Enter();
            return;
        }
        EnbClientAvatarData.CopyInto(Task88.LooksOf(slot), View84.Looks88);
        *View84.Ship244 = *Task88.ShipOf(slot);
        View84.StopPlay(1);
        View84.Marked1CC[1] = true;
        View84.Marked1CC[2] = true;
        Task88.GoNext();
    }

    /// <summary>0055ED20 (by decompile): the buttons and their texts; "delete" only with a character, "continue" only with a slot.</summary>
    private void MakeReady()
    {
        for (int i = 0; i < Buttons9C.Length; i++)
            if (Buttons9C[i] is { } button && !button.IsEnabled()) SetButton(i, true);
        if ((uint)Chosen90 >= Slots || !ThereE4[Chosen90]) SetButton(Delete, false);
        if (Chosen90 < 0) SetButton(Continue, false);
        WaitsF9 = false;
    }

    /// <summary>0055EF90 (by decompile): nothing can be used. (The characters can be clicked on, but <see cref="OnAction"/> does nothing.)</summary>
    private void Dim()
    {
        for (int i = 0; i < Buttons9C.Length; i++)
            if (Buttons9C[i] is { } button && button.IsEnabled()) SetButton(i, false);
    }

    private void SetButton(int i, bool on)
    {
        if (Buttons9C[i] is not { } button || View84.Models1B8[0] is not { } model) return;
        button.SetEnabled(on);
        var text = EnbAttachedTexts.Instance!.Get(ButtonText(i), model);
        text.Field2FC = on ? 1f : Dimmed;
        text.Byte4C5 = 0;
    }

    /// <summary>0055F6D0(event, gadget) (RET 8; raw), on the interface's map with the key 0: a sound when a gadget the mouse is on begins to flash. (No gadget: reported, 00B76BEC, line 0x46F.)</summary>
    private static void OnFlash(ref EnbFlashingGadgetEvent e)
    {
        if (e.Gadget is not { } gadget)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B76BEC, 0x00B7BEA0, 0x46F);
            return;
        }
        if (gadget.Flash20.Present && (gadget.Flags2C & 4) != 0) EnbRslSoundSystem.LoadAudioResource("Login_Mouse_Over_Buttons"u8, 2);
    }
}
