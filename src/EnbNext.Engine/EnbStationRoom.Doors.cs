using System.Numerics;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

// The ship that comes in, the doors to the other rooms, what keeps the player apart from the people and the camera from the walls, and what the server hears of where he is.
public sealed unsafe partial class EnbStationRoom
{
    /// <summary>+0x190: an object of the client for his ship, while the light of a tow is on it: an effect needs one.</summary>
    public EnbClientGameObject? Carrier190 { get; private set; }

    /// <summary>+0x220: the id of that effect; 0 for none.</summary>
    public uint Tow220 { get; private set; }

    /// <summary>+0x1B8: so many seconds until the gadgets are sorted anew by how far they are from him.</summary>
    public float Seconds1B8 { get; internal set; } = 0.5f;

    /// <summary>+0x1BC: where the camera was, as the walls let it.</summary>
    public EnbMatrix3D Camera1BC { get; private set; }

    // 00B8A8B0.
    private static readonly byte[][] s_dockSounds = ["terren_space_ship_dock_1.wav\0"u8.ToArray(), "jenquai_space_ship_dock_1.wav\0"u8.ToArray(), "progen_space_ship_dock_1.wav\0"u8.ToArray(), "terren_space_ship_dock_1.wav\0"u8.ToArray()];

    // 00B8AA7C: the bone of each way out.
    private static readonly string[] s_ways = ["cam_door_fd_out", "", "", "", "cam_door_fd_out", "cam_door_lf_out", "cam_door_bk_out", "cam_door_rt_out", "", "cam_door_lf_out", "", "", "", "", "", "cam_door_rt_out"];

    private static float FrameSeconds
    {
        get
        {
            var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
            return EnbX87.MulU32(dx8.TextureClock - dx8.PreviousTextureClock, 0.001f);
        }
    }

    // 006415B0, in its order: his ship is on its place, and the hangar's movement begins; one that was towed appears in a light.
    partial void LetShipIn()
    {
        var sclient = Client40!.GetSClient()!;
        int whose = Whose;
        if (Ship184 is { } ship)
        {
            var place = Mesh84.Model1C!.GetBoneTransform("ship");
            AddToScene(ship);
            ship.SetTransform(in place);
        }

        string hangar = HangarOf(whose) + (Has(InfoB4, 6) ? "a2" : "a");
        bool towed = sclient is EnbSClient { AsksForTow13C1: true };
        if (towed) ShowTow();
        else EnbRslSoundSystem.LoadAudioResource(s_dockSounds[whose is >= 0 and < 4 ? whose : 3], 2);
        Mesh84.QueueAnimation(0, 0, $"{hangar}.{hangar}{(towed ? "-tele" : "-in")}", 0, 0, 0, 0, -1);        // 00B8B704, 00B8B714, 00B8B724, 00B8B734
        Mesh84.Step();
        (Byte1FD, Byte200) = (false, true);
        if (sclient is EnbSClient client) client.AsksForTow13C1 = false;
    }

    // 006418F0: a new one; it is where the bone of the ship is, as large as the ship.
    private void MakeCarrier()
    {
        EndCarrier();
        if (Ship184 is not { } ship || Client40 is not EnbSClient client) return;       // retail reads through a null
        var carrier = EnbClientGameObject.Create(client, 0x29, client.TakeOwnEffectId());
        carrier.PositionState = EnbRenderBonePositionState.New(Mesh84.Model1C, carrier.PositionState, "ship");
        carrier.SetRenderObj(ship, -1, 1f);
        carrier.SetRadius(ship.GetBoundingSphere().Radius);         // vt+0xF0
        client.AddGameObject(carrier);
        Carrier190 = carrier;
    }

    // 00641AB0, and at the start of the destructor (00633B8E).
    private void EndCarrier()
    {
        if (Carrier190 is not { } carrier) return;
        (Client40 as EnbClientBase)?.RemoveGameObject(carrier.ObjectId);
        carrier.Destroy();
        Carrier190 = null;
    }

    // 006417D0: the effect 0x30E on it. None: reported ("!effect" 00B8B748, line 0xEED).
    private void ShowTow()
    {
        MakeCarrier();
        if (Client40 is not EnbSClient client) return;
        ReadOnlySpan<float> offset = stackalloc float[3];
        var effect = EnbEffectFactory.CreateEffectFromDefinition(0x30E, client.TakeOwnEffectId(), 0, ((IEnbGameObjectFrameClient)client).Time10BC, client, 1f, offset, 1f, -1, false);
        if (effect is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B8B748, File, 0xEED);
            return;
        }

        if (Carrier190 is { } carrier) effect.Slot10()?.SetSourceObjectId(carrier.ObjectId);
        client.Effects.Register(effect, ViewB0.Scene70, ViewB0.Camera6C);
        Tow220 = effect.Id;
    }

    // 00636D5A..00636D88, first of all in Close.
    private void EndTow()
    {
        if (Tow220 == 0) return;
        (Client40 as EnbSClient)?.FindLiveEffectById(Tow220)?.MarkTreeForRemoval();
        Tow220 = 0;
    }

    // 0063FF80: twice in a second the gadgets are sorted, and, while he moves, the server hears where he is; once when his beam is over.
    partial void StepTelling()
    {
        float seconds = FrameSeconds;
        if (Seconds1B8 > 0f)
        {
            Seconds1B8 -= seconds;
            if (Seconds1B8 < 0f)
            {
                Seconds1B8 = 0.5f;
                SortByDistance();
            }
        }

        if (PlayerCC?.Person04 is not { } person) return;       // retail reads through a null
        if ((DoingD0 & 0x40) != 0 && person.F380 == 0 && !ViewB0.HasWindow) Tell(0);
        if (Byte1FD || ViewB0.HasPanel || Signs1F8 is { Open7C: true }) return;
        if (person.F2F8 == 0)
        {
            Seconds1B4 = 0f;
            return;
        }

        if (!(Seconds1B4 >= 0f)) return;
        Seconds1B4 -= seconds;
        if (!(Seconds1B4 < 0f)) return;
        Seconds1B4 = 0.5f;
        TellWhere();
    }

    // 0063E2B0, with +0xD0; bit 0 says that he runs. Not on his way through a door (+0x21C).
    partial void TellWhere()
    {
        if (Byte21C || PlayerCC?.Person04 is not { } person) return;
        float[] at = person.F330;
        int doing = person.F2F4 != 0 ? DoingD0 | 1 : DoingD0;
        Client40!.GetSClient()!.SendStationPlace(Math.Max(RoomAC, -1), (float)Math.Atan2(at[4], at[0]), new Vector3(at[3], at[7], at[11]), doing);     // 008C26B0
        SortByDistance();
    }

    /// <summary>00641FA0: what is nearer to him is pressed first: 1 to 999, a unit each. The list is closed meanwhile; not as in retail only when something has another distance, for each time makes what hangs in the lists anew.</summary>
    public void SortByDistance()
    {
        if (PlayerCC?.Person04 is not { } person) return;
        if (!Sorts(person, false)) return;
        CloseMesh();
        Sorts(person, true);
        OpenMesh();
    }

    // True when one of them has another distance; and with that written. Any order does, each is asked by itself.
    private bool Sorts(EnbClientAvatarObject person, bool writes)
    {
        bool other = false;
        foreach (var door in Doors118) other |= Sorts(door, person, writes);
        if (RoomAC == 0) other |= Sorts(Ship180, person, writes);
        foreach (var terminal in TerminalsF8) other |= Sorts(terminal, person, writes);
        foreach (var occupant in People13C) other |= Sorts(occupant?.Gadget14, person, writes);
        foreach (var pair in _othersD4) other |= Sorts(pair.Value.Gadget14, person, writes, true);
        return other;
    }

    private static bool Sorts(EnbUiButtonGadget? gadget, EnbClientAvatarObject person, bool writes, bool ofOthers = false)
    {
        if (gadget?.Object30 is not { } robj) return false;
        robj.ValidateTransform();
        person.ValidateTransform();
        int distance = SortOf(new Vector3(person.Transform.M14 - robj.Transform.M14, person.Transform.M24 - robj.Transform.M24, person.Transform.M34 - robj.Transform.M34), ofOthers);
        if (gadget.Sort0C == distance) return false;
        if (writes) gadget.SetSort(distance);
        return true;
    }

    // Raw: every step a float, and for the other players in another order (006423ED on; so has 0063BB10) than for what the room has.
    internal static int SortOf(Vector3 d, bool ofOthers)
    {
        int distance = (int)MathF.Sqrt(ofOthers ? d.Z * d.Z + d.Y * d.Y + d.X * d.X : d.X * d.X + d.Z * d.Z + d.Y * d.Y);
        return distance > 999 ? 999 : distance < 1 ? 1 : distance;
    }

    // 00641C00: nobody of the room lets him nearer than five.
    partial void KeepApart()
    {
        if (PlayerCC?.Person04 is not { } person) return;
        float[] at = person.F330;
        foreach (var occupant in People13C)
        {
            if (occupant?.Person04 is not { } other) continue;
            other.ValidateTransform();
            float x = at[3] - other.Transform.M14, y = at[7] - other.Transform.M24, z = at[11] - other.Transform.M34;
            float square = y * y + z * z + x * x, distance = MathF.Sqrt(square);
            if (!(distance < 5f)) continue;
            float missing = 5f - distance;
            if (square != 0f)
            {
                float r = EnbCollisionMath.InvSqrt(square);
                (x, y, z) = (r * x, y * r, z * r);
            }

            at[3] = x * missing + at[3];
            at[7] = at[7] + y * missing;
            at[11] = at[11] + z * missing;
        }
    }

    // 0063FCB0: he is nearer than five to a way out: he goes through it. The server hears it, and the room behind goes on with the keys he holds, and with where he stood beside the middle of the door.
    partial void StepDoors()
    {
        for (int i = 0; i < MaxPlaces; i++)
        {
            int way = RoomAC * MaxPlaces + i;
            if (s_behind[way] < 0 || ViewB0.Info1B4 == null || ViewB0.Info1B4->FindRoom((uint)s_behind[way]) == null || s_ways[way].Length == 0) continue;
            if (PlayerCC?.Person04 is not { } person) return;
            var door = Mesh84.Model1C!.GetBoneTransform(s_ways[way]);
            person.ValidateTransform();
            float x = person.Transform.M14 - door.M14, y = person.Transform.M24 - door.M24;
            if (!(MathF.Sqrt(x * x + y * y) < 5f)) continue;
            int to = s_from[way];
            Tell(4);
            SendRoomChange(to, RoomAC);
            ViewB0.Walk1EC = (Key214, Key215, Key216, Key217, Byte1B3);
            OwnWalk?.KeepKeys();
            ViewB0.ChangeRoom(to);
            StandStill();
            Byte21C = true;
            ViewB0.Offset1E0 = new Vector3(x * 0.9f, y * 0.9f, 0f);        // 00AEEDD4
        }
    }

    /// <summary>00641B00: he stands, and no key is held.</summary>
    public void StandStill()
    {
        PlayerCC?.Person04?.StopAll();
        ForgetKeys();
        Key21A = Byte1B3 = false;
    }

    /// <summary>A box of so much on each side of its middle goes from there: what of the room is solid (type 2) or a floor (4) is in its way?</summary>
    internal bool IsInTheWay(Vector3 from, Vector3 move, float half, int type, out EnbCastResultStruct result)
    {
        var box = new EnbOBBoxClass { M11 = 1f, M22 = 1f, M33 = 1f, Center = from, Extent = new Vector3(half) };
        var world = new EnbOBBoxCollisionTest(in box, move, new EnbCastResultStruct { Fraction = 1f }, type);
        var room = Mesh84.Model1C!;
        room.ValidateTransform();
        var test = world;
        world.ToSpace(room.Transform.OrthonormalInverse(), out test.Box, out test.Move, out test.SweepMin, out test.SweepMax);
        bool hit = room.CastOBBox(ref test);
        result = test.Result;
        return hit;
    }

    // 0063E930: from two over his head to the camera there must be room for a box of one; else the camera is where that ends, and only half the way there from where it was.
    partial void KeepCameraInRoom(ref EnbMatrix3D place)
    {
        var person = PlayerCC!.Person04!;
        person.ValidateTransform();
        var from = new Vector3(person.Transform.M14, person.Transform.M24, person.Transform.M34 + (person.F234 + 1f) + 1f);
        var move = new Vector3(place.M14 - from.X, place.M24 - from.Y, place.M34 - from.Z);
        if (IsInTheWay(from, move, 0.5f, 2, out var result))
        {
            float part = result.Fraction;
            place.M14 = (move.X * part + from.X + Camera1BC.M14) * 0.5f;
            place.M24 = (from.Y + move.Y * part + Camera1BC.M24) * 0.5f;
            place.M34 = (from.Z + move.Z * part + Camera1BC.M34) * 0.5f;
        }

        Camera1BC = place;
    }

    /// <summary>0063F0D0(from, to) (RET 8): there is a wall between them.</summary>
    public bool IsWallBetween(Vector3 from, Vector3 to) => IsInTheWay(from, to - from, 0.1f, 2, out _);

    /// <summary>00640150: "/starbase reset": he stands on the bone "safe_spot" (00B8B6E8), turned by lot.</summary>
    public void GoToSafeSpot00640150()
    {
        if (PlayerCC?.Person04 is not { } person) return;
        var m = Mesh84.Model1C!.GetBoneTransform("safe_spot");
        float angle = EnbNext.Rendering.EnbRetailCameraRandomSource.Process.Scale(6.2831855f);        // 00BDB1C0, 00AE9B28
        float c = (float)Math.Cos(angle);
        double s = Math.Sin(angle);
        Turn(ref m.M11, ref m.M21, c, s);
        Turn(ref m.M12, ref m.M22, c, s);
        Turn(ref m.M13, ref m.M23, c, s);
        ViewB0.PlaceAt(person, in m, false);
        TellWhere();

        static void Turn(ref float x, ref float y, float c, double s) => (x, y) = (c * x - EnbX87.MulToFloat(y, s), y * c + EnbX87.MulToFloat(x, s));
    }

    // For the tests.
    internal void StepDoorsNow() => StepDoors();
    internal void KeepApartNow() => KeepApart();
    internal void SendPlaceNow() => TellWhere();

    internal EnbMatrix3D KeepCameraNow(EnbMatrix3D place)
    {
        KeepCameraInRoom(ref place);
        return place;
    }
}
