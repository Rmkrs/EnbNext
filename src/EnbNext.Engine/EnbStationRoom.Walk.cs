using System.Numerics;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

// The frame of a room, the keys that walk, and the camera behind the player.
public sealed unsafe partial class EnbStationRoom
{
    /// <summary>+0x1FE, +0x1FF, +0x201, +0x21B: he is on his way to a door, or out of the station; his camera is somewhere else.</summary>
    public bool Byte1FE, Byte1FF, Byte201, Byte21B;

    // 00B8AA08 of the keys: the name of the player's key and what it is here; the last number says that it is let go.
    private static readonly byte[][] s_keyNames = ["Move Forward Toggle"u8.ToArray(), "First Person"u8.ToArray(), "Avatar Run"u8.ToArray(), "Move Backward"u8.ToArray(), "Move Backward"u8.ToArray(), "Move Forward"u8.ToArray(), "Move Forward"u8.ToArray(),
        "Tilt Down"u8.ToArray(), "Tilt Down"u8.ToArray(), "Tilt Up"u8.ToArray(), "Tilt Up"u8.ToArray(), "Turn Left"u8.ToArray(), "Turn Left"u8.ToArray(), "Turn Right"u8.ToArray(), "Turn Right"u8.ToArray(), "Restore Camera"u8.ToArray()];
    private static readonly byte[] s_keyIds = [0x1D, 0x1B, 0x1C, 0x1F, 0x20, 0x21, 0x22, 0x27, 0x28, 0x29, 0x2A, 0x23, 0x24, 0x25, 0x26, 0x1E];
    private const ushort LetGoFlag = 0x1000;

    // The three keys before the pairs, and the one behind them, have no way back.
    private static ushort FlagOf(int key) => key is > 2 and < 15 && (key & 1) == 0 ? LetGoFlag : (ushort)0;

    /// <summary>vt+0x70 00637130(keys) (RET 4); none: reported ("!manager" 00B7D218, line 0x51A).</summary>
    protected override void AddKeys(IEnbClientKeys? keys)
    {
        if (keys is null) EnbRetailReport.ReportFailIfTriggered(0x00B7D218, File, 0x51A);
        else for (int i = 0; i < s_keyIds.Length; i++) keys.AddKeys(Keys4C, s_keyNames[i], s_keyIds[i], FlagOf(i));
    }

    /// <summary>vt+0x74 00637A90(keys) (RET 4); none: line 0x532.</summary>
    protected override void RemoveKeys(IEnbClientKeys? keys)
    {
        if (keys is null) EnbRetailReport.ReportFailIfTriggered(0x00B7D218, File, 0x532);
        else for (int i = 0; i < s_keyIds.Length; i++) keys.RemoveKeys(Keys4C, s_keyNames[i], FlagOf(i));
    }

    // EnbStationRoom.Doors.cs, and EnbStationRoom.Click.cs, EnbStationRoom.Names.cs and EnbStationRoom.Players.cs.
    partial void LetShipIn();
    partial void StepTelling();
    partial void StepApproach();
    partial void StepNearness();
    partial void KeepApart();
    partial void StepNames();
    partial void StepSpeakers();
    partial void StepDoors();

    /// <summary>vt+0x60 00638390, in its order.</summary>
    public override void Step()
    {
        if (RoomAC == 0 && Countdown1AC > 0 && --Countdown1AC == 0) LetShipIn();
        StepShip();
        StepTelling();
        StepApproach();
        Steer();
        StepNearness();
        StepLeavers();
        AnimatePeople();
        KeepApart();
        FollowPlayer();
        StepNames();
        StepSpeakers();
        base.Step();
        StepArrival();
        StepDoors();
        // The person of the sheet is the one of the room.
        if ((Client40!.GetSClient() as EnbSClient)?.Player1284 is EnbPlayerWindows { CharacterA4: EnbCharacterWindow { SkillsB4.SheetC0: { Open7C: true } sheet } }) sheet.StepPicture();
    }

    /// <summary>0063AAF0: all of them, the player first; he does not go through a wall, but where he is sent he goes straight.</summary>
    public void AnimatePeople()
    {
        if (PlayerCC?.Person04 is { } player)
        {
            player.AnimateFrame();
            if (player.Way318.Count == 0)
            {
                OwnWalk?.Redirect(player);
                KeepInRoom(player);
                PutOnFloor(player);
            }
        }

        foreach (var occupant in People13C)
        {
            occupant?.Person04?.AnimateFrame();
            occupant?.Ambient08?.AnimateFrame();
        }

        foreach (var pair in _othersD4)
        {
            pair.Value.Person04!.AnimateFrame();
            PutOnFloor(pair.Value.Person04);
        }
    }

    // 0063BC30(person) (RET 4): the step as the walls let it. One that ten of them do not let is not made: he is back where he was a while ago. That place (+0x1EC) goes with him, a length behind.
    private void KeepInRoom(EnbClientAvatarObject person)
    {
        var before = person.GetPlaceBefore();
        int tries = 0;
        while (tries < 10)
        {
            tries++;
            if (!person.CollideStep(Mesh84.Model1C)) break;
        }

        if (tries >= 10)        // 0063BC66: also when the tenth finds nothing any more
        {
            float[] at = person.F330;
            (at[0], at[1], at[2], at[3]) = (before.M11, before.M12, before.M13, Placed1EC.X);
            (at[4], at[5], at[6], at[7]) = (before.M21, before.M22, before.M23, Placed1EC.Y);
            (at[8], at[9], at[10], at[11]) = (before.M31, before.M32, before.M33, Placed1EC.Z);
            return;
        }

        float x = before.M14 - Placed1EC.X, y = before.M24 - Placed1EC.Y, z = before.M34 - Placed1EC.Z;
        if (MathF.Sqrt(x * x + y * y + z * z) > 1f) Placed1EC = new Vector3(before.M14, before.M24, before.M34);
    }

    // A page of the browser is open, or the one of the chat: it has its own mouse.
    private static bool Browses(IEnbInterfaceClient sclient)
        => sclient.ChatPanel127C is EnbChatPanel chat && (IEnbBrowserLinks.Instance?.Open34 == true || chat.PageF8 is EnbPopupBrowserWindow || chat.Page104 is EnbPopupBrowserWindow);       // its +0xEC

    private static int PictureOf(IEnbInterfaceClient sclient) => (sclient.Mouse1274 as EnbInterfaceMouse)?.Picture0C ?? PlainMouse;

    private static void ShowMouse(IEnbInterfaceClient sclient, int picture, bool browses)
    {
        if (PictureOf(sclient) != picture && !browses) sclient.Mouse1274.SetPicture00515120(picture);
    }

    // The same question in 0063A100 and 00639630.
    private bool MayAct(IEnbInterfaceClient sclient, EnbClientAvatarObject person)
        => person.F380 == 0 && !Byte1FC && !Byte1FD && !Byte1FE && !Byte1FF && !Byte200 && !Byte201 && person.Way318.Count == 0 && !ViewB0.HasPanel && Signs1F8 is not { Open7C: true } && sclient.IsStateCurrent();

    private void ForgetKeys()
    {
        Key214 = Key215 = Key216 = Key217 = Key218 = Key219 = false;
        OwnWalk?.ForgetKeys();
    }

    /// <summary>0063A100: the player does what the keys say, or, with the right button down (<see cref="Key21A"/>), the place of the mouse. Not while something else moves him or a window is open. No sclient: reported ("sclient" 00B766B4, line 0x7D4).</summary>
    public void Steer()
    {
        if (Client40!.GetSClient() is not { } sclient)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B766B4, File, 0x7D4);
            return;
        }

        bool browses = Browses(sclient);
        if (!EnbInputHandlers.KeyboardQuery(2, 0)) Key21A = false;
        var person = PlayerCC?.Person04;
        if (person is null || !MayAct(sclient, person))
        {
            OwnWalk?.Hold(this);
            if (PictureOf(sclient) < 0x16) ShowMouse(sclient, PlainMouse, browses);
            if (person is null || person.Way318.Count != 0) return;     // retail reads through a null
            StandStill();
            return;
        }

        bool types = (sclient.ChatPanel127C as EnbChatPanel)?.Window138 is { IsTyping: true };
        if (types) ForgetKeys();
        EnbInputHandlers.GetMousePosition(out float x, out float y);
        bool aside = EnbInputHandlers.KeyboardQuery(0x11, 0);
        bool runs = (sclient.OptionsManager as EnbOptionsManager)?.GetBoolean("Starbase_Default_Run"u8) == true;        // 00B8B444
        if (OwnWalk?.Steer(this, person, aside, runs, types) == true)
        {
            if (OwnWalk is not { LooksRound: true }) ShowPlainMouseAgain(sclient, browses);
            return;
        }

        person.SetRuns(runs);
        if (Key21A) SteerByMouse(sclient, person, x, y, aside, browses);
        else SteerByKeys(sclient, person, x, y, aside, browses);
    }

    // 0063A2CE..0063A5C4. The mouse goes from 0 to 1 over the screen: in the middle he goes on, at the edges he only turns; its picture says where to.
    private void SteerByMouse(IEnbInterfaceClient sclient, EnbClientAvatarObject person, float x, float y, bool aside, bool browses)
    {
        bool up = y < 0.5f, middle = x > 0.4f && x < 0.6f;
        if (x > 0.2f && x < 0.8f && !aside)
        {
            if (middle) ShowMouse(sclient, 0x12, browses);
            person.WalkForward((person.F2F8 & 2) == 0);
        }
        else if (!Byte1B3) person.StopWalking();

        if (y < 0.5f) person.LookDown(0.5f - y);
        else if (y > 0.5f) person.LookUp(y - 0.5f);

        if (x < 0.5f)
        {
            if (aside)
            {
                person.StopTurning();
                person.LookAsideDown(0.5f - x);
            }
            else
            {
                person.StopLookingAside();
                person.TurnLeft(0.5f - x);
            }

            if (!middle) ShowMouse(sclient, up ? 0x11 : 0xF, browses);
        }
        else if (x > 0.5f)
        {
            if (aside)
            {
                person.StopTurning();
                person.LookAsideUp(x - 0.5f);
            }
            else
            {
                person.StopLookingAside();
                person.TurnRight(x - 0.5f);
            }

            if (!middle) ShowMouse(sclient, up ? 0x13 : 0x15, browses);
        }
    }

    private void ShowPlainMouseAgain(IEnbInterfaceClient sclient, bool browses)
    {
        if (((FloorB8!.Flags2C >> 2 & 1) != 0 && (FloorB8.Flags2C >> 4 & 1) != 0) || PictureOf(sclient) < 0x16) ShowMouse(sclient, PlainMouse, browses);
    }

    // Next's own, in the place of the player's keys while it walks.
    private EnbNextStationWalk? OwnWalk => (Client40?.GetSClient() as EnbSClient)?.OwnWalk;

    // 0063A5C9..0063A84C. With Ctrl the edges of the screen turn the camera round him.
    private void SteerByKeys(IEnbInterfaceClient sclient, EnbClientAvatarObject person, float x, float y, bool aside, bool browses)
    {
        ShowPlainMouseAgain(sclient, browses);
        if (Key214) person.WalkForward((person.F2F8 & 2) == 0);
        else if (Key215) person.WalkBack((person.F2F8 & 1) == 0);
        else if (!Byte1B3) person.StopWalking();

        if (Key217)
        {
            if (aside)
            {
                person.StopTurning();
                person.LookAsideUp(1f);
            }
            else
            {
                person.StopLookingAside();
                person.TurnRight(1f);
            }
        }
        else if (Key216)
        {
            if (aside)
            {
                person.StopTurning();
                person.LookAsideDown(1f);
            }
            else
            {
                person.StopLookingAside();
                person.TurnLeft(1f);
            }
        }
        else if (x > 0.99f && aside)
        {
            person.StopTurning();
            person.LookAsideUp(1f);
        }
        else if (x < 0.01f && aside)
        {
            person.StopTurning();
            person.LookAsideDown(1f);
        }
        else
        {
            person.StopLookingAside();
            person.StopTurning();
        }

        if (Key218) person.LookDown(1f);
        else if (Key219 || y > 0.99f && aside) person.LookUp(1f);
        else if (y < 0.01f && aside) person.LookDown(1f);
        else person.StopLooking();
    }

    // 0063E930(place): nearer to him than a wall between them.
    partial void KeepCameraInRoom(ref EnbMatrix3D place);

    /// <summary>0063B310: the camera goes with him, but not while it is at a terminal or at a person, or on its way there. Until it has come to him once (+0x1B1) it goes within a second.</summary>
    public void FollowPlayer()
    {
        if (Byte21B || PlayerCC?.Person04 is not { } person || Byte200 || Byte1B2 || Byte1FD) return;
        var place = person.GetCameraPlace();
        if (person.F2F5 != 0 && !Byte1FC) KeepCameraInRoom(ref place);
        if (Byte1B1)
        {
            if (ViewB0.SecondsE4 == 0f) Byte1B1 = false;
            ViewB0.MoveCamera(in place, 1, false);
        }
        else if (SpeakerC4 < 0 && ChosenC0 < 0) ViewB0.PutCamera(in place);
    }

    // 00B90C60: the window of each kind of terminal.
    private static readonly sbyte[] s_windows = [5, 6, 7, 8, 9, 13, 14, -1, -1, -1];

    /// <summary>006390A0: who has docked stands in the hangar once the ship is in; once the camera has come to a terminal or to a person its window opens; who leaves is gone from the picture, and with the end of the doors' movement from the station.</summary>
    public void StepArrival()
    {
        if (Byte1FD) return;
        var view = ViewB0;
        var model = Mesh84.Model1C!;
        if (RoomAC == 0 && Byte200)
        {
            if (Mesh84.IsAnimationOver(0, false))
            {
                SendRoomChange(RoomAC, -1);
                if (ExtraBC is { } extra) PutPlayer(extra.GetBoneTransform(SpawnOf(0x11)));
                else PutPlayer(SpawnOf(4), false, false);
                PlayerCC!.Person04?.Beam(2);
                (Byte200, Byte1FC, Byte1B1) = (false, true, true);
            }
            else view.PutCamera(model.GetBoneTransform("camera_3rd"));      // 00B8B400
        }

        if (Byte1FC && view.SecondsE4 == 0f)
        {
            Byte1FC = false;
            var info = InfoB4;
            if (SpeakerC4 >= 0) OpenTalk(info == null ? null : info->FindPerson((uint)SpeakerC4));
            else if (ChosenC0 >= 0 && info != null && info->FindPlace((uint)ChosenC0) is var chosen && chosen != null) view.OpenWindow(s_windows[chosen->Kind04], 0);      // one it does not have retail reads through
        }

        if (!Byte201 || PlayerCC is not { Person04: { } person } player || person.Way318.Count != 0) return;
        if (Mesh84.IsAnimationOver(0, false))
        {
            view.LeaveStation();
            Byte201 = false;
        }

        if (person.F380 != 0 || !person.IsBodyHidden()) return;
        person.RemoveFromScene();
        player.Name0C!.SetHidden(true);
        person.SetBodyHidden(false);
    }

    private string SpawnOf(int last) => $"Spawn{(Client40?.GetSClient() as EnbSClient)?.OwnWalk?.PickSpawn(last) ?? EnbGameRandom.Bdbb84.Pick(0, last):00}";      // 00B8B4B0

    // 00639323..00639426: he speaks, and his name stands over it.
    private void OpenTalk(EnbStationPerson* who)
    {
        if (who == null || who->Role18 is < 0 or > 9) return;
        ViewB0.OpenWindow(0xB, (uint)who->Field04);
        if (ViewB0.Talk190 is not { } talk || (People13C[SpeakerC4]?.Person04 ?? People13C[SpeakerC4]?.Ambient08) is not { } person) return;
        byte* name = stackalloc byte[2 * EnbClientAvatarData.NameSize + 2];
        int length = EnbClientAvatarData.FullName(person.AvatarData, name);
        talk.SetName(new ReadOnlySpan<byte>(name, length + 1));
    }
}
