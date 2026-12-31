using System.Numerics;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

// The other players in the room: the packets 0x9E (0063E5C0), 0xA0 (0063CF30) and 0x85 (006437A0), who speaks (006425D0), and those who go. The lines for the log (0xA9B, 0xAF2, 0xB16, 0xC04) are left out: they only name the players.
public sealed unsafe partial class EnbStationRoom
{
    /// <summary>The id of the event of another player: this and his own.</summary>
    public const int ActionOthers = 100;

    /// <summary>Somebody who goes to another room (8 bytes): +0 who, +4 for how many seconds.</summary>
    public struct Leaver
    {
        public uint Id00;
        public float Seconds04;
    }

    /// <summary>+0xD4: the other players by their id. A managed map, as it holds managed people: it is walked without a block, and changed only when somebody comes or goes.</summary>
    private readonly Dictionary<uint, EnbStationOccupant> _othersD4 = [];
    public Dictionary<uint, EnbStationOccupant> OthersD4 => _othersD4;

    /// <summary>+0xEC: those who go. On the retail heap, from the first one on.</summary>
    private EnbHeapList<Leaver> _leaversEC;
    public int LeaverCount => _leaversEC.Head == null ? 0 : _leaversEC.Count;

    /// <summary>0063D280(id) (RET 4): that player, or null.</summary>
    public EnbStationOccupant? FindOther(uint id) => _othersD4.GetValueOrDefault(id);

    /// <summary>0063E8F0(id) (RET 4): he goes.</summary>
    public bool IsLeaving(uint id)
    {
        if (_leaversEC.Head == null) return false;
        for (var node = _leaversEC.First; node != _leaversEC.Head; node = node->Next)
            if (node->Value.Id00 == id) return true;
        return false;
    }

    // 0063E5C0(id, where he looks, place, what he does) (RET 0x10; raw): the player himself and one who goes hear nothing. Somebody new comes when the client knows his looks; one who is there has one place more to go to.
    partial void PutAvatarHere(uint id, float orient, Vector3 position, int action)
    {
        if (IsLeaving(id) || Client40?.GetSClient() is not EnbSClient sclient || sclient.PlayerObjectId == id) return;
        float cos = (float)Math.Cos(orient), sin = (float)Math.Sin(orient);
        var place = new EnbMatrix3D { M11 = cos, M12 = 0f - sin, M14 = position.X, M21 = sin, M22 = cos, M24 = position.Y, M33 = 1f, M34 = position.Z };
        if (FindOther(id) is not { } occupant)
        {
            if (sclient.FindAvatarData(id) is not null) AddOther(sclient, id, in place, action);
            return;
        }

        // 0063D1F0(id, place, what) (RET 0x38)
        occupant.Person04!.AddToWay(in place, true);
        occupant.Doing18 = action;
        occupant.Person04.SetRuns((action & 1) != 0);
    }

    // 0063CA50(id, place, what he does) (RET 0xC; raw), while the window is closed: with the bit 0x40 he comes in a beam.
    private void AddOther(EnbSClient sclient, uint id, in EnbMatrix3D place, int action)
    {
        var sort = new EnbLocalInterfaceSort(this);
        try
        {
            CloseMesh();
            if (sclient.TakeAvatar(id) is { } person)
            {
                var occupant = new EnbStationOccupant { Id00 = id, Person04 = person, Doing18 = action };
                person.SetTransform(place);
                PutPerson(person, in place);
                person.SetShadow(true);
                person.SetF204(1);
                person.F2BC!.SetLodBias(1f);
                occupant.Guild10 = ViewB0.MakePersonText(EnbStationText.Guild);
                if (sclient.FindClientObjectByObjectId(id) is { } ship && ship.GetGuildName() != null) occupant.TakeGuild(ship, new Vector3(0.33f, 0.33f, 0.99f));
                person.SetRuns((action & 1) != 0);
                occupant.Name0C = ViewB0.MakePersonText(EnbStationText.Player);
                occupant.ShowNames();
                _othersD4[id] = occupant;
                occupant.Gadget14 = MakeGadget(person.F2BC, true, 0, true);
                Gadgets64.Add(occupant.Gadget14, (int)id + ActionOthers, View48, true, true);
                AddToScene(person);
            }

            OpenMesh();
            if ((action & 0x40) != 0) FindOther(id)?.Person04!.Beam(2);
        }
        finally { sort.Close(); }
    }

    // 0063D060(id) (RET 4), while the window is closed.
    private void RemoveOther(uint id)
    {
        CloseMesh();
        if (_othersD4.Remove(id, out var occupant))
        {
            occupant.Person04!.EndBeam();
            LetOther(occupant);
        }

        OpenMesh();
    }

    private void LetOther(EnbStationOccupant occupant)
    {
        if (occupant.Gadget14 is { } gadget) Gadgets64.Remove(gadget);
        occupant.End();
    }

    // 0063CF30(id, room) (RET 8): once he is on his way (0063E770) he is gone; out of the hangar of the station he goes in a beam.
    partial void MoveAvatarHere(uint id, int room)
    {
        if (IsLeaving(id)) return;
        if (_leaversEC.Head == null) _leaversEC.Construct();
        *_leaversEC.Append() = new Leaver { Id00 = id };
        if (RoomAC != 0 || room != -1 || FindOther(id)?.Person04 is not { } person) return;
        person.EndBeam();
        person.Beam(3);
    }

    /// <summary>0063E770 (raw), in the room's frame: who goes is gone at the end of his way and of his beam, or after ten seconds.</summary>
    internal void StepLeavers()
    {
        if (_leaversEC.Head == null) return;
        var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
        float seconds = EnbX87.MulU32(dx8.TextureClock - dx8.PreviousTextureClock, 0.001f);
        for (var node = _leaversEC.First; node != _leaversEC.Head;)
        {
            ref var leaver = ref node->Value;
            leaver.Seconds04 = seconds + leaver.Seconds04;
            if (FindOther(leaver.Id00)?.Person04 is { } person && !(leaver.Seconds04 > 10f) && (person.Way318.Count != 0 || person.F380 != 0))
            {
                node = node->Next;
                continue;
            }

            RemoveOther(leaver.Id00);
            node = _leaversEC.Erase(node);
        }
    }

    // 006437A0(id, looks) (RET 8): one who has bought another look stands where he stood.
    partial void ReplaceAvatarHere(uint id, EnbAvatarData* looks)
    {
        if (Client40?.GetSClient() is not EnbSClient sclient)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B766B4, File, 0x1054);
            return;
        }

        sclient.Avatars.Remove(id);
        sclient.Avatars.CreateAndCacheAvatar(sclient.PlayerObjectId, id, EnbClientAvatarData.From(looks), sclient.Bridge128C);
        if (FindOther(id) is not { } occupant) return;
        int action = occupant.Doing18;
        occupant.Person04!.ValidateTransform();
        var place = occupant.Person04.Transform;
        RemoveOther(id);
        AddOther(sclient, id, in place, action);
    }

    /// <summary>006425D0(first name, colour) (RET 8): over that player stands "....." with its quotes in the colour, coming and going, for two seconds (0063AC60 puts his name back).</summary>
    public void MarkSpeaker(byte* name, Vector3 colour)
    {
        foreach (var occupant in _othersD4.Values)
        {
            if (!IsNamed(occupant.Person04!.AvatarData, name)) continue;
            occupant.Speaks20 = 2f;
            var text = occupant.Name0C!;
            text.SetTextWidgetText("\".....\"\0"u8, 0);         // 00B8B204
            EnbStationOccupant.SetColour(text, colour);
            text.SetBlinking(true);
            return;
        }
    }

    // The capitals do not count.
    private static bool IsNamed(EnbClientAvatarData data, byte* name)
    {
        for (int i = 0; i < EnbClientAvatarData.NameSize; i++)
        {
            byte a = data.Bytes[0xD4 + i], b = name[i];
            if (a != b && (a is >= (byte)'A' and <= (byte)'Z' ? a + 32 : a) != (b is >= (byte)'A' and <= (byte)'Z' ? b + 32 : b)) return false;
            if (a == 0) return true;
        }

        return name[EnbClientAvatarData.NameSize] == 0;
    }

    // 0063C890, when the room closes: they stand still where they are. Those who go are forgotten too.
    partial void ForgetOthers()
    {
        foreach (var occupant in _othersD4.Values)
        {
            var person = occupant.Person04!;
            person.EndBeam();
            person.ClearWay(false);
            person.StopAll();
            LetOther(occupant);
        }

        _othersD4.Clear();
        if (_leaversEC.Head != null) _leaversEC.Destruct();
        _leaversEC = default;
    }

    /// <summary>SendStationRoomTransition 0063E4B0(to, from) (RET 8): the server hears that the player goes to another room; -1 for none.</summary>
    internal void SendRoomChange(int to, int from) => Client40!.GetSClient()!.SendRoomChange(Math.Max(to, -1), Math.Max(from, -1));
}
