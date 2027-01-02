using System.Numerics;
using System.Text;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

// Loaded, opened and closed (00634140, 006366A0, 00636D50).
public sealed unsafe partial class EnbStationRoom
{
    // 00B8AA18: the booths of the traders (EnbStationPerson.Booth). 00B90C2C: the pictures over the terminals.
    private static readonly string[] s_booths = ["VB_WEAPON", "VB_SYSTEM", "VB_CORE", "VB_CONSUMABLE", "VB_JUNK", "VB_COMPONENT", "VB_RESOURCE", "VB_BLACKMKT"],
        s_pictures = ["ico_refinery", "ico_analyze", "ico_manufacture", "ico_jobs", "ico_browser", "ico_ship_con", "ico_ava_con", "ico_encyclo", "ico_encyclo", "ico_encyclo"];

    // 00B8AA3C, 00B8AABC, 00B8AB3C, 00B8AB7C, four for each room: the bone of a door, the kind of the room behind it (-1: none ever), the number of that room, and where the camera stands when he comes from there.
    private static readonly string?[] s_doors = ["door_forward", null, null, null, "door_forward", "door_left", "door_back", "door_right", "door_forward", "door_left", "door_back", "door_right", "door_forward", "door_left", "door_back", "door_right"];
    private static readonly sbyte[] s_behind = [1, -1, -1, -1, -1, 2, 0, 3, -1, 1, -1, -1, -1, -1, -1, 1], s_from = [1, -1, -1, -1, -1, 3, 0, 2, -1, 1, -1, -1, -1, -1, -1, 1];
    private static readonly string[] s_cameras = ["cam_door_fd_in", "", "", "", "cam_door_fd_in", "cam_door_lf_in", "cam_door_bk_in", "cam_door_rt_in", "", "cam_door_lf_in", "", "", "", "", "", "cam_door_rt_in"];

    /// <summary>The bone of a door, and the kind of the room behind it, -1 for none.</summary>
    public static (string? Bone, int Kind) GetDoor(int room, int door) => (s_doors[room * MaxPlaces + door], s_behind[room * MaxPlaces + door]);

    // 00B8A9A0..00B8AA00: the sign over a door by the kind of the room behind it; a room with its flag 7 is something else at the Jenquai and at the stations of none of the three.
    private static string SignOf(uint kind, bool other, int whose) => kind switch
    {
        0 => "sn_hangar",
        1 => "sn_maindeck",
        2 => other && whose is not (0 or 1 or 2) ? "sn_casino" : "sn_npclounge",
        3 => other && whose == 1 ? "sn_const" : "sn_merchants",
        _ => "sn_lounge",
    };

    private static EnbRenderObjClass? Make(string name) => EnbW3DAssetManager.Instance!.CreateRenderObj(name);

    /// <summary>A model of its own for a place, on that bone; not there, it stays away.</summary>
    private static EnbRenderObjClass? Hang(string name, EnbRenderObjClass on, string bone, bool local)
    {
        if (Make(name) is not { } made) return null;
        if (local) EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(made, false);
        on.AddSubObjectToBone(made, bone);
        return made;
    }

    // One of +0x194.
    private void AddPart(EnbRenderObjClass? made)
    {
        if (made is not null) _parts194.Add(made);
    }

    private EnbUiButtonGadget MakeGadget(EnbRenderObjClass? robj, bool inRoom, uint looks, bool behind)
    {
        var gadget = new EnbUiButtonGadget(robj, in inRoom ? ref ViewB0.Layer80 : ref Layer88, 5, looks);
        gadget.Flags2C |= 0x400;        // it does not flash
        if (behind) gadget.SetLastSortGroup(true);
        return gadget;
    }

    /// <summary>vt+0x54 00634140 (raw), in its order: the floor; the window of the signs; the player; those who belong here; the terminals; the doors; the player's ship; the bar and the tables; the sounds; what moves in the room; its name.</summary>
    public override void Load()
    {
        var sort = new EnbLocalInterfaceSort(this);
        try
        {
            FloorB8 = new EnbStationFloorGadget { Client = Client40!.GetSClient() };
            FloorB8.SetLastSortGroup(true);
            FloorB8.SetSort(1000);
            Gadgets64.Add(FloorB8, ActionFloor, View48, true, false);
            AddMeshGadget(FloorB8);
            var model = Mesh84.Model1C!;
            model.Bits |= EnbRenderObjBits.NoLodPrepare;
            MakeSigns();
            var info = InfoB4;
            EnbMeshModelClass.PriGradientFix = true;
            try
            {
                LoadPlayer();
                for (int i = 0; i < MaxPeople; i++)
                    if (info != null && info->FindPerson((uint)i) is var person && person != null) LoadPerson(model, person, i);
            }
            finally { EnbMeshModelClass.PriGradientFix = false; }

            LoadTerminals(model, info);
            LoadDoors(model);
            LoadShip();
            if (Has(info, 2)) AddPart(Hang(LetterOf(Whose) + "bar05", model, "bar", false));                    // 00B8B324, 00B8B320
            for (int i = 0; Has(info, 3) && $"table{i:00}" is var table && model.GetBoneIndex(table) != 0; i++) AddPart(Hang(LetterOf(Whose) + "bar07", model, table, false));       // 00B8B314, 00B8B308
            LoadMoving(model, info);
        }
        finally { sort.Close(); }
    }

    // 006342D4..00634556: his person is counted by the client too. (One the client does not have yet has no name; retail reads through it.)
    private void LoadPlayer()
    {
        var player = PlayerCC = new EnbStationOccupant();
        player.Name0C = ViewB0.MakePersonText(EnbStationText.Player);
        var sclient = Client40!.GetSClient()!;
        player.Person04 = sclient.TakeAvatar(sclient.PlayerId112C);
        var name = player.Name0C!;
        name.SetTextWidgetText(player.Person04 is { } person ? FirstName(person.AvatarData, stackalloc byte[EnbClientAvatarData.NameSize + 1]) : "\0"u8, 0);
        EnbStationOccupant.SetColour(name, new Vector3(0.33f, 0.33f, 0.99f));

        var guild = player.Guild10 = ViewB0.MakePersonText(EnbStationText.Guild)!;
        if ((Client40 as EnbClientBase)?.GetOwnGuildName() != null && Client40.GetPlayerObject() is { } ship) player.TakeGuild(ship, Vector3.Zero);       // without a valid colour retail has what lies on the stack

        EnbStationOccupant.SetHiddenText(guild, EnbStationOccupant.TextOf(in player.Tag24));
    }

    private static ReadOnlySpan<byte> FirstName(EnbClientAvatarData data, Span<byte> to)
    {
        to.Clear();
        data.Bytes.AsSpan(0xD4, EnbClientAvatarData.NameSize).CopyTo(to);
        return to;
    }

    // 00634584..00634CFB. Who is not in the room's model is left out; one who walks about needs no place in it.
    private void LoadPerson(EnbRenderObjClass model, EnbStationPerson* who, int slot)
    {
        EnbStationOccupant occupant;
        if (who->Field1C != 0)
        {
            People13C[slot] = occupant = new EnbStationOccupant();
            MakeAmbient(who, occupant);
            if (occupant.Ambient08 is { } ambient) AddPersonGadget(occupant, ambient, slot);
            return;
        }

        string bone = $"avatar{slot:00}";       // 00B8B3AC
        if (model.GetBoneIndex(bone) == 0) return;
        People13C[slot] = occupant = new EnbStationOccupant();
        if (who->Role18 == 9)
        {
            // The black market is a booth alone. Not as in retail: its gadget is freed once, with the occupant; there the window's list frees it again.
            var booth = Hang(s_booths[who->Booth], model, bone, true);
            occupant.Gadget14 = MakeGadget(booth, true, 0, false);
            Gadgets64.Add(occupant.Gadget14, slot + ActionPeople, View48, true, true);
            booth?.ReleaseRef();
            return;
        }

        var person = occupant.Person04 = new EnbClientAvatarObject(EnbClientAvatarData.From(&who->Looks20), 1, 0, (Client40!.GetSClient() as EnbSClient)?.EnvironmentMap1338);
        PutPerson(person, model.GetBoneTransform(bone));
        person.SetF204(1);
        person.SetShadow(true);
        AddPersonGadget(occupant, person, slot);
        occupant.Tag24.Assign(in who->Name08);
        if (who->Booth < 0) return;
        EnbMeshModelClass.PriGradientFix = false;
        AddPart(Hang(s_booths[who->Booth], model, bone, false));
        EnbMeshModelClass.PriGradientFix = true;
    }

    // +0x330: where he is, as his own steps have it.
    private static void PutPerson(EnbClientAvatarObject person, in EnbMatrix3D m)
    {
        float[] at = person.F330;
        (at[0], at[1], at[2], at[3]) = (m.M11, m.M12, m.M13, m.M14);
        (at[4], at[5], at[6], at[7]) = (m.M21, m.M22, m.M23, m.M24);
        (at[8], at[9], at[10], at[11]) = (m.M31, m.M32, m.M33, m.M34);
    }

    private void AddPersonGadget(EnbStationOccupant occupant, EnbClientAvatarObject person, int slot)
    {
        occupant.Gadget14 = MakeGadget(person.F2BC, true, 0, true);
        Gadgets64.Add(occupant.Gadget14, slot + ActionPeople, View48, true, true);
    }

    // 00634D0A..00634FF0: in the hangar they hang on the wall, on bones of the extra model.
    private void LoadTerminals(EnbRenderObjClass model, EnbStationRoomInfo* info)
    {
        bool onWall = RoomAC == 0 && ExtraBC is not null;
        var on = onWall ? ExtraBC! : model;
        for (int i = 0; i < MaxPlaces; i++)
        {
            string bone = onWall ? $"wallterm{i:00}" : $"terminal{i:00}";       // 00B8B39C, 00B8B38C
            if (on.GetBoneIndex(bone) == 0 || info == null) continue;
            var place = info->FindPlace((uint)i);
            if (place == null) continue;
            if (Hang(LetterOf(Whose) + (onWall ? "_wall_term" : "_monitor"), on, bone, true) is not { } terminal) continue;       // 00B8B37C, 00B8B36C
            Terminals108[i] = terminal;
            if (place->Kind04 != -1) AddPart(Hang(s_pictures[place->Kind04], on, bone, false));
            var gadget = TerminalsF8[i] = MakeGadget(terminal, false, 3, true);
            Gadgets64.Add(gadget, i + ActionTerminals, View48, true, false);
        }
    }

    // 00635006..00635601: a door where a room lies behind it, else a wall. A door is off until somebody stands before it.
    private void LoadDoors(EnbRenderObjClass model)
    {
        var station = ViewB0.Info1B4;
        for (int i = 0; i < MaxPlaces; i++)
        {
            var (bone, kind) = GetDoor(RoomAC, i);
            if (bone is null) continue;
            var behind = kind < 0 || station == null ? null : station->FindRoom((uint)kind);
            if (behind == null)
            {
                Doors128[i] = Hang(RoomAC == 0 ? HangarOf(Whose) + s_walls[0] : $"{LetterOf(Whose)}bar{s_walls[RoomAC]}", model, bone, true);       // 00B76254, 00B8B354
                continue;
            }

            if (Hang(LetterOf(Whose) + "bar06", model, bone, true) is not { } door) continue;       // 00B8B360
            Doors128[i] = door;
            var gadget = Doors118[i] = MakeGadget(door, false, 3, false);
            gadget.SetEnabled(false);
            gadget.SetLastSortGroup(true);
            Gadgets64.Add(gadget, i + ActionDoors, View48, true, false);
            AddPart(Hang(SignOf((uint)kind, Has(behind, 7), Whose), model, bone, false));
        }
    }

    // 0063560D..00635825: the ship itself, and a gadget as large as the place for it, 0.6 of it in each direction. Without that place ("ExtraBones" 00B8B330, line 0x35E) the ship is the gadget. (An extra model without the bone has a gadget without an object.)
    private void LoadShip()
    {
        if (RoomAC != 0 || Client40!.GetPlayerObject() is not { } player) return;
        if (player.RenderObject is not { } ship) return;        // retail does not ask
        ship.AddRef();
        Ship184 = ship;
        EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(ship, false);
        EnbClientAvatarObject.SetLowestLod(ship);
        ship.SetLodBias(100f);
        ship.SetHidden(false);
        EnbShipUtils.PlayAnimation(ship, 1, 1f);
        AddShipGadget(ship, 0x35E, true);
    }

    private void AddShipGadget(EnbRenderObjClass ship, int line, bool scales)
    {
        EnbRenderObjClass? place;
        if (ExtraBC is not null) place = ExtraBC.GetSubObjectByName("ship_extents00");      // 00B8B340
        else
        {
            EnbRetailReport.ReportAssertionFailure(0x00B8B330, File, line);
            ship.AddRef();
            place = ship;
        }

        if (scales) place?.Scale(0.6f, 0.6f, 0.6f);
        Ship180 = MakeGadget(place, false, 3, true);
        Gadgets64.Add(Ship180, ActionShip, View48, true, true);
        place?.ReleaseRef();
    }

    // 00635AAC..00635D95: the sounds of the room and of its model; then each "..._1md", "..._2md" there is, with its movement round and round.
    private void LoadMoving(EnbRenderObjClass model, EnbStationRoomInfo* info)
    {
        byte[] own = Encoding.Latin1.GetBytes(model.GetName() ?? "");
        ViewB0.LoadSounds(RoomAC, model, own);
        string name = EnbStationView.ModelOf(RoomAC, Whose) + Number(info);         // 00B8ABBC
        for (int i = 1; ; i++)
        {
            string part = $"{name}_{i}md";     // 00B8B2FC, 00B8B2F0, 00B8B2E4
            var made = Make(part);
            ViewB0.LoadMeshSounds(RoomAC, made, own);
            if (made is null) return;
            _moving1A0.Add(made);
            var moves = EnbW3DAssetManager.Instance!.GetHAnim($"{part}.{name}_{i}an");     // 00B8B2CC, 00B8B2B4, 00B8B2A0
            made.SetAnimation(moves, 0f, 1);
            moves?.ReleaseRef();
        }
    }

    // ---- open and closed ----

    /// <summary>vt+0x58 006366A0 (raw), in its order. Who has just docked sees the hangar from "camera_3rd", and his ship comes in with the fourth frame; who comes from another room stands in its door.</summary>
    public override void Open()
    {
        var sort = new EnbLocalInterfaceSort(this);
        try
        {
            OpenMesh();
            Signs1F8?.SetView(View48, false);
            var sclient = Client40!.GetSClient()!;
            var assets = EnbW3DAssetManager.Instance!;
            (sclient as EnbSClient)?.EnvironmentMap1338?.BuildReflectionTextures(assets.Dx8!, assets, 100000, 1);
            var model = Mesh84.Model1C!;
            ViewB0.SetModel(1, model);
            Byte21C = Byte1B3 = Byte1B2 = false;
            ChosenC0 = SpeakerC4 = FieldC8 = -1;
            Doors138.AsSpan().Clear();
            int before = ViewB0.Before58;
            if (before == -1)
            {
                ViewB0.PutCameraAtBone("camera_3rd");       // 00B8B400
                Byte1FD = true;
                Countdown1AC = 4;
            }
            else
            {
                // Not as in retail, where he is in no scene at all when no door leads here from there: then he stands at the first door. Only the doors change the room, so nobody gets here that way.
                int door = s_from.AsSpan(RoomAC * MaxPlaces, MaxPlaces).IndexOf((sbyte)before);
                if (door < 0)
                {
                    door = Array.FindIndex(s_cameras, RoomAC * MaxPlaces, MaxPlaces, static x => x.Length != 0) - RoomAC * MaxPlaces;
                    ViewB0.Offset1E0 = default;
                }

                ComeIn(s_cameras[RoomAC * MaxPlaces + door]);
                Byte200 = Byte1FC = Byte1B1 = false;
            }

            var info = InfoB4;
            if (RoomAC == 0)
            {
                if (Ship184 is { } ship && Countdown1AC == 0)
                {
                    var place = model.GetBoneTransform("ship");         // 00B7EFA4
                    AddToScene(ship);
                    ship.SetTransform(in place);
                }

                string hangar = HangarOf(Whose) + (Has(info, 6) ? "a2" : "a");      // 00B8B3F0, 00B8B3E4
                ViewB0.Animate(model, $"{hangar}.{hangar}-1", 1, true, false);
            }

            sclient.SendUiTrigger(RoomAC switch { 0 => 0x1F, 1 => 0x25, 2 => 0x23, 3 => 0x21, _ => 0x27 });
            foreach (var person in People13C)
            {
                if (person is null) continue;
                if ((person.Person04 ?? person.Ambient08) is { } who) AddToScene(who);
                EnbStationOccupant.Drop(ref person.Name0C);
                person.Name0C = ViewB0.MakePersonText(EnbStationText.Person);
                if (person.Tag24.Length != 0)
                {
                    EnbStationOccupant.Drop(ref person.Guild10);
                    person.Guild10 = ViewB0.MakePersonText(EnbStationText.Person);
                }

                person.ShowNames();
            }

            LightPeople();
            foreach (var part in _parts194) part.SetHidden(false);
            foreach (var part in _moving1A0) model.AddSubObjectToBone(part, "root");        // 00B8B3DC
            if (Has(info, 8)) ViewB0.SetFog(new Vector3(info->Field18[0], info->Field18[1], info->Field18[2]), BitConverter.Int32BitsToSingle(info->Field10), BitConverter.Int32BitsToSingle(info->Field14));
            if (PlayerCC?.Person04 is { } player && sclient.OptionsManager is { } options) player.F2F5 = (byte)(options.GetBoolean("Starbase_Third_Person_Mode"u8) ? 1 : 0);        // 00B8B3BC
            sclient.Mouse1274.SetPicture00515120(PlainMouse);
            sclient.Mouse1274.Restore00515400();
        }
        finally { sort.Close(); }
    }

    // The scene's vt+0xC and 007621A0: into the scene of the rooms, with a light of its own.
    private void AddToScene(EnbRenderObjClass robj)
    {
        var scene = ViewB0.Scene70!;
        scene.AddRenderObject(robj);
        scene.CreateEnvironment(robj);
    }

    /// <summary>vt+0x5C 00636D50, in its order; the destructor does it once more. Not as in retail: the text with what somebody is goes with his name, where retail leaves one more of them in the scene of the interface at each visit.</summary>
    public override void Close()
    {
        EndTow();
        Ship184?.RemoveFromScene();
        var view = ViewB0;
        if (view.Scene70 is not null) view.ClearFog();
        for (int i = 0; i < EnbStationView.Animations; i++) view.StopAnimation(i);
        view.ClearModel(1);
        ForgetLights();
        var model = Mesh84.Model1C;
        foreach (var part in _moving1A0) model?.RemoveSubObject(part);
        foreach (var part in _parts194) part.SetHidden(true);
        foreach (var person in People13C)
        {
            if (person is null) continue;
            person.Person04?.RemoveFromScene();
            person.Ambient08?.RemoveFromScene();
            EnbStationOccupant.Drop(ref person.Name0C);
            EnbStationOccupant.Drop(ref person.Guild10);
        }

        if (PlayerCC is { } player)
        {
            if (player.Person04 is { } who)
            {
                (who.F230, who.F36C) = (1, 0);
                who.SetShadow(false);
                who.EndBeam();
                who.RemoveFromScene();
            }

            player.Name0C?.SetHidden(true);
            player.Guild10?.SetHidden(true);
        }

        Client40?.GetSClient()?.SendUiTrigger(RoomAC switch { 0 => 0x20, 1 => 0x26, 2 => 0x24, 3 => 0x22, _ => 0x27 });
        CloseMesh();
        ForgetOthers();
    }
}
