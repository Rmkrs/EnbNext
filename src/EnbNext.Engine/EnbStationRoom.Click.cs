using System.Numerics;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

// What a click and a key do in a room, what the mouse says of what is near, and the doors that open.
public sealed unsafe partial class EnbStationRoom
{
    /// <summary>+0x1B0: the booth of the black market is open.</summary>
    public bool Byte1B0 { get; private set; }

    // 00B8AAFC, 00B90BF8.
    private static readonly byte[]?[] s_doorNames = ["To Main Deck\0"u8.ToArray(), null, null, null, "To Player Hall\0"u8.ToArray(), "To Lounge\0"u8.ToArray(), "To Hangar\0"u8.ToArray(), "To Bazaar\0"u8.ToArray(), null, "To Main Deck\0"u8.ToArray(), null, null, null, null, null,
        "To Main Deck\0"u8.ToArray()];
    private static readonly byte[][] s_terminalNames = ["Refining\0"u8.ToArray(), "Analyze\0"u8.ToArray(), "Manufacturing\0"u8.ToArray(), "Jobs\0"u8.ToArray(), "Intergalactic Net\0"u8.ToArray(), "Customize Ship\0"u8.ToArray(), "Customize Avatar\0"u8.ToArray(), "Training\0"u8.ToArray(),
        "SolSec\0"u8.ToArray(), "Bank\0"u8.ToArray()];

    // 00B8A8D8, 00B8A900, 00B8A928.
    private static readonly byte[][] s_undockSounds = ["terren_space_ship_undock_1.wav\0"u8.ToArray(), "jenquai_space_ship_undock_1.wav\0"u8.ToArray(), "progen_space_ship_undock_1.wav\0"u8.ToArray(), "terren_space_ship_undock_1.wav\0"u8.ToArray()];
    private static readonly byte[][] s_openSounds = ["terren_station_door_1.wav\0"u8.ToArray(), "jenquai_station_door_1.wav\0"u8.ToArray(), "progen_station_door_1.wav\0"u8.ToArray(), "terren_station_door_1.wav\0"u8.ToArray()];
    private static readonly byte[][] s_closeSounds = ["terran_station_door_close\0"u8.ToArray(), "jenquai_station_door_close\0"u8.ToArray(), "progen_station_door_close\0"u8.ToArray(), "terran_station_door_close\0"u8.ToArray()];

    private void Play(byte[][] sounds) => EnbRslSoundSystem.LoadAudioResource(sounds[Whose is >= 0 and < 4 ? Whose : 3], 2);

    /// <summary>Nothing else moves him, and no window is open.</summary>
    internal bool TakesKeys => !(Byte1FC || Byte1FD || Byte1FE || Byte1FF || Byte200 || Byte201 || ViewB0.HasPanel || Signs1F8 is { Open7C: true });

    /// <summary>vt+0x68 00638500(id) (RET 4), only while nothing else moves him and no window is open: the ship (he leaves), a person, a terminal, another player (from 100 on), and the keys of the room.</summary>
    public override bool OnAction(int id)
    {
        if (!TakesKeys) return false;
        if (id >= ActionOthers)
        {
            Begin(ActionOthers, id - ActionOthers);
            return true;
        }

        var person = PlayerCC?.Person04;
        switch (id)
        {
            case ActionShip:
                if (person is { Way318.Count: 0 }) Undock(person);
                return true;
            case >= ActionPeople and < ActionPeople + MaxPeople:
                EnbRslSoundSystem.LoadAudioResource("ButtonClick02.wav\0"u8, 2);        // 00B7AA68
                Begin(ActionPeople, id - ActionPeople);
                return true;
            case >= ActionTerminals and < ActionTerminals + MaxPlaces:
                EnbRslSoundSystem.LoadAudioResource("ButtonClick02.wav\0"u8, 2);
                Begin(ActionTerminals, id - ActionTerminals);
                return true;
            case 0x1B:
                if (person is not null && !Byte1B1) ChangePerson(person);
                return true;
            case 0x1C:
                if (Options?.FindBoolean("Starbase_Default_Run"u8) is var runs && runs != null) runs->Value = (byte)(runs->Value == 0 ? 1 : 0);
                return true;
            case 0x1D:
                if (person is not { Way318.Count: 0 }) return true;
                if (Byte1B3) person.StopWalking();
                else if ((person.F2F8 & 1) == 0) person.WalkForward(false);
                Byte1B3 = !Byte1B3;
                return true;
            case 0x1E:
                if (person is not null) person.F310 = person.F30C = 0f;
                return true;
            case 0x1F or 0x20: Key215 = id == 0x1F; return true;
            case 0x21 or 0x22: Key214 = id == 0x21; return true;
            case 0x23 or 0x24: Key216 = id == 0x23; return true;
            case 0x25 or 0x26: Key217 = id == 0x25; return true;
            case 0x27 or 0x28: Key219 = id == 0x27; return true;
            case 0x29 or 0x2A: Key218 = id == 0x29; return true;
            case 0x2B or 0x2C: Key21A = id == 0x2B; return true;
            default: return false;
        }
    }

    private EnbOptionsManager? Options => Client40!.GetSClient()?.OptionsManager as EnbOptionsManager;

    // 006385B1..00638760: the ship lifts off, he goes in a beam, and with the end of the movement the station is over (StepArrival).
    private void Undock(EnbClientAvatarObject person)
    {
        ShowPlainMouse();
        ViewB0.MoveCameraToBone("camera_leave", 6, false, 0f);          // 00B8B480
        Mesh84.ClearOwnItems();         // 005B9830: the one of the way in is still at work, at its last frame
        string hangar = HangarOf(Whose) + (Has(InfoB4, 6) ? "a2" : "a");
        Mesh84.QueueAnimation(0, 0, $"{hangar}.{hangar}-out", 0, 0, 0, 0, -1);         // 00B8B460, 00B8B470
        Play(s_undockSounds);
        person.Beam(3);
        Tell(4);
        SendRoomChange(-1, RoomAC);
        Byte21C = Byte1FC = Byte201 = Byte1B2 = true;
        StandStill();
        ViewB0.Walk1EC = default;
        (Client40!.GetSClient() as EnbSClient)?.PlayersDeeds?.Launched();
    }

    // 0063880A..006388F0: the first person or the third, and the player's option with it.
    private void ChangePerson(EnbClientAvatarObject person)
    {
        person.F2F5 = (byte)(person.F2F5 == 0 ? 1 : 0);
        var place = person.GetCameraPlace();
        ViewB0.PutCamera(in place);
        Camera1BC = place;
        if (Options is { } options && options.FindBoolean("Starbase_Third_Person_Mode"u8) is var third && third != null) third->Value = person.F2F5;
    }

    // 0063B5A0.
    private void ShowPlainMouse()
    {
        var sclient = Client40!.GetSClient()!;
        ShowMouse(sclient, PlainMouse, Browses(sclient));
        ViewB0.HideMouseText();
    }

    // 0063B630(kind, slot) (RET 8).
    private void Begin(int kind, int slot)
    {
        ChosenC0 = SpeakerC4 = FieldC8 = -1;
        switch (kind)
        {
            case ActionPeople: BeginTalk(slot); break;
            case ActionTerminals: BeginTerminal(slot); break;
            case ActionOthers:
                FieldC8 = slot;
                OpenSigns();
                break;
        }

        ShowPlainMouse();
    }

    // EnbStationRoom.Players.cs.
    partial void OpenSigns();

    private void BeginTalk(int slot)
    {
        SpeakerC4 = slot;
        PlayerCC?.Person04?.StopAll();
        FaceEachOther(slot);
        var info = InfoB4;
        if (info != null && info->FindPerson((uint)slot) is var who && who != null && who->Role18 == 9)
        {
            ViewB0.Animate(People13C[slot]?.Gadget14?.Object30, "vb_blackmkt.vb_blackmkt-1", 0, false, false);         // 00B8B510
            Byte1B0 = true;
        }

        Tell(0x20);
    }

    private void BeginTerminal(int slot)
    {
        var info = InfoB4;
        var place = info == null ? null : info->FindPlace((uint)slot);
        if (place != null && place->Kind04 == 4 && IEnbBrowserLinks.Instance?.Open34 == true)
        {
            fixed (byte* text = "Cannot activate web terminal while using the embedded browser feature\0"u8) Client40!.GetSClient()!.AddChatMessage(0x13, text, false);        // 00B8B554
            return;
        }

        ChosenC0 = slot;
        PlayerCC?.Person04?.StopAll();
        FaceTerminal(slot);
        if (ViewB0 is EnbStationView { KeepsRoom: true } view) view.HoldCamera();       // not in retail: with the Modern UI the camera stays where it is, and only he turns
        else LookAtTerminal(slot);
        Byte1FC = true;
        Tell(0x10);
    }

    private void LookAtTerminal(int slot)
    {
        if (RoomAC == 0 && ExtraBC is { } extra) ViewB0.MoveCamera(extra.GetBoneTransform($"cam_wterm{slot:00}"), 1, true);     // 00B8B544
        else ViewB0.MoveCameraToBone($"cam_terminal{slot:00}", 1, false, 0f);           // 00B8B530
    }

    // To (d, up x d, up), where the person stands.
    private static void Turn(EnbClientAvatarObject person, Vector3 d, Vector3 up, float sign)
    {
        var m = person.Transform;
        float x = up.Y * d.Z - up.Z * d.Y, y = up.Z * d.X - d.Z * up.X, z = d.Y * up.X - up.Y * d.X;
        (m.M11, m.M21, m.M31) = (sign * d.X, sign * d.Y, sign * d.Z);
        (m.M12, m.M22, m.M32) = (sign * x, sign * y, sign * z);
        (m.M13, m.M23, m.M33) = (up.X, up.Y, up.Z);
        person.GoTo(in m);
    }

    private static Vector3 Direction(float x, float y, float z)
    {
        float square = y * y + z * z + x * x;
        if (square == 0f) return new Vector3(x, y, z);
        float r = EnbCollisionMath.InvSqrt(square);
        return new Vector3(x * r, y * r, z * r);
    }

    // 0063D2F0(slot) (RET 4): the player and one of the room turn to each other, and the camera goes between them. One who walks about stands first; his way waits.
    private void FaceEachOther(int slot)
    {
        if (PlayerCC?.Person04 is not { } player || People13C[slot] is not { } occupant) return;
        if (occupant.Person04 is { } person) FaceEachOther(player, person);
        if (occupant.Ambient08 is not { } ambient) return;
        ambient.KeepWay();
        ambient.SetGoesOn(false);
        FaceEachOther(player, ambient);
    }

    private void FaceEachOther(EnbClientAvatarObject player, EnbClientAvatarObject person)
    {
        person.ValidateTransform();
        player.ValidateTransform();
        var (a, b) = (player.Transform, person.Transform);
        var d = Direction(a.M14 - b.M14, a.M24 - b.M24, a.M34 - b.M34);
        var up = new Vector3(a.M13, a.M23, a.M33);
        Turn(person, d, up, 1f);
        Turn(player, d, up, -1f);
        ViewB0.MoveCamera(player.GetTalkCamera(person), 1, true);
        Byte1FC = true;
    }

    /// <summary>0063DCD0(slot) (RET 4): he turns to a terminal. A slot there cannot be: reported (line 0xB84).</summary>
    private void FaceTerminal(int slot)
    {
        if (slot is < 0 or >= MaxPlaces)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B8B648, File, 0xB84);
            return;
        }

        if (TerminalsF8[slot] is null || Terminals108[slot] is not { } terminal || PlayerCC?.Person04 is not { } player) return;
        terminal.ValidateTransform();
        player.ValidateTransform();
        var (t, m) = (terminal.Transform, player.Transform);
        Turn(player, Direction(t.M14 - m.M14, t.M24 - m.M24, t.M34 - m.M34), new Vector3(m.M13, m.M23, m.M33), 1f);
    }

    // 00638DA0, in its order: the window over the room is gone.
    partial void ReturnHere()
    {
        if (!Byte1FD || PlayerCC?.Person04 is not { } person) return;       // only a room that was left; retail reads through a null person
        (Byte1FD, Byte1FC, Byte1B1) = (false, true, true);
        ViewB0.MoveCamera(person.GetCameraPlace(), 1, true);
        if (Byte1B0 && SpeakerC4 >= 0)
        {
            ViewB0.Animate(People13C[SpeakerC4]?.Gadget14?.Object30, "vb_blackmkt.vb_blackmkt-2", 0, false, false);        // 00B8B490
            Byte1B0 = false;
        }

        ChosenC0 = SpeakerC4 = FieldC8 = -1;
        Byte1B3 = false;
        foreach (var gadget in TerminalsF8) gadget?.SetEnabled(true);
        foreach (var occupant in People13C)
        {
            if (occupant is null) continue;
            occupant.Gadget14?.SetEnabled(true);
            if (occupant.Ambient08 is not { } ambient) continue;
            ambient.TakeSecondWay();
            ambient.SetGoesOn(true);
        }

        if (!ViewB0.HasWindow) Tell(0);
        StandStill();
    }

    // 00639030(text) (RET 4).
    partial void SayHere(ReadOnlySpan<byte> text)
    {
        if (SpeakerC4 < 0 || People13C[SpeakerC4] is not { } occupant || (occupant.Person04 ?? occupant.Ambient08) is not { } who) return;
        fixed (byte* line = text) who.ReadLine(line);        // 00784A50
    }

    // 00640110(what) (RET 4).
    partial void SetDoingHere(int what)
    {
        if (what == 0 && ViewB0.HasWindow) return;
        Tell(what);
    }

    // Bits 2 and 4 of the flags: it is under the mouse, and can be seen.
    private static bool IsUnderMouse(EnbGadget gadget) => (gadget.Flags2C >> 2 & 1) != 0 && (gadget.Flags2C >> 4 & 1) != 0;

    // 00831E90 below 3 (00AE7960), he with 3.
    private static bool IsNear(EnbClientAvatarObject who, EnbRenderObjClass what, float radius)
    {
        who.ValidateTransform();
        what.ValidateTransform();
        return EnbClientDistance.BetweenSurfaces(new Vector3(who.Transform.M14, who.Transform.M24, who.Transform.M34), 3f, new Vector3(what.Transform.M14, what.Transform.M24, what.Transform.M34), radius) < 3f;
    }

    // 00639630, in its order: what is near and under the mouse can be pressed and says what it is.
    partial void StepNearness()
    {
        ViewB0.HideMouseText();         // first of all, in each frame (0063963F)
        var sclient = Client40!.GetSClient()!;
        bool browses = Browses(sclient);
        if (PlayerCC?.Person04 is not { } player || !MayAct(sclient, player))
        {
            Ship180?.SetEnabled(false);
            foreach (var gadget in TerminalsF8) gadget?.SetEnabled(false);
            foreach (var occupant in People13C) occupant?.Gadget14?.SetEnabled(false);
            foreach (var pair in _othersD4) pair.Value.Gadget14?.SetEnabled(false);
            return;
        }

        if (Key21A || OwnWalk is { LooksRound: true }) return;
        var view = ViewB0;
        for (int i = 0; i < MaxPlaces; i++)
        {
            if (Doors118[i] is not { Object30: { } door } gadget || !IsUnderMouse(gadget) || !IsNear(player, door, 10f)) continue;
            if (!browses) sclient.Mouse1274.SetPicture00515120(7);
            if (s_doorNames[RoomAC * MaxPlaces + i] is { } name) view.ShowMouseText(name);
        }

        if (RoomAC == 0 && Ship180 is { } ship)
        {
            bool near = ship.Object30 is { } place && IsUnderMouse(ship) && IsNear(player, place, 100f);
            ship.SetEnabled(near);
            if (near)
            {
                if (!browses) sclient.Mouse1274.SetPicture00515120(7);
                view.ShowMouseText("Exit Starbase\0"u8);        // 00B8B4EC
            }
        }

        var info = InfoB4;
        for (int i = 0; i < MaxPlaces; i++)
        {
            if (TerminalsF8[i] is not { } gadget) continue;
            bool near = gadget.Object30 is { } robj && IsUnderMouse(gadget) && IsNear(player, robj, 5f);
            if (near)
            {
                var place = info == null ? null : info->FindPlace((uint)i);
                if (place == null) EnbRetailReport.ReportFailIfTriggered(0x00B8B4E0, File, 0x796);
                else
                {
                    view.ShowMouseText(s_terminalNames[place->Kind04]);
                    if (!browses) sclient.Mouse1274.SetPicture00515120(6);
                }

                near = place != null;
            }

            gadget.SetEnabled(near);
        }

        foreach (var occupant in People13C)
        {
            if (occupant?.Gadget14 is not { Object30: { } robj } gadget) continue;
            // A booth has nobody: retail asks for its place through a null, and it is the booth's own here.
            var who = (EnbRenderObjClass?)(occupant.Person04 ?? occupant.Ambient08);
            bool near = IsUnderMouse(gadget) && !robj.IsHidden() && IsNear(player, who ?? robj, 6f);
            gadget.SetEnabled(near);
            if (!near) continue;
            if (who is null) view.ShowMouseText("Black Market\0"u8);        // 00B8B4D0
            if (!browses) sclient.Mouse1274.SetPicture00515120(5);
        }

        foreach (var pair in _othersD4)
        {
            if (pair.Value is not { Gadget14: { } gadget, Person04: { } other } occupant) continue;
            if (!IsUnderMouse(gadget) || !IsNear(player, other, 6f))
            {
                gadget.SetEnabled(false);
                continue;
            }

            if (!browses) sclient.Mouse1274.SetPicture00515120(5);
            bool free = (occupant.Doing18 & 0x3E) == 0 && other.Way318.Count == 0 && !IsLeaving(pair.Key);
            view.ShowMouseText(free ? "\0"u8 : "Busy\0"u8);         // 00B8B4BC
            gadget.SetEnabled(free);
        }
    }

    // 0063C590: a door is open while the player or another one is near. One animation after the other: a door that moves is not turned round.
    partial void StepSpeakers()
    {
        for (int i = 0; i < MaxPlaces; i++)
        {
            bool open = false;
            if (Doors118[i]?.Object30 is { } door)
            {
                open = PlayerCC?.Person04 is { } player && IsNear(player, door, 10f);
                if (!open)
                    foreach (var pair in _othersD4)
                        if (pair.Value.Person04 is { } other && IsNear(other, door, 10f))
                        {
                            open = true;
                            break;
                        }
            }

            if (Doors138[i] == open || !ViewB0.AnimationIsOver(i + 2)) continue;
            string letter = LetterOf(Whose);
            ViewB0.Animate(Doors128[i], $"{letter}bar06.{letter}bar06-1", i + 2, false, !open);         // 00B8B5A8
            Play(open ? s_openSounds : s_closeSounds);
            Doors138[i] = open;
        }
    }

    // For the tests.
    internal void StepNearnessNow() => StepNearness();
    internal void StepSpeakersNow() => StepSpeakers();
}
