using EnbNext.Engine.Packets;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>A place in a room of a station where something can be used (0xC bytes): a terminal, or a wall terminal of the hangar.</summary>
public struct EnbStationPlace
{
    /// <summary>+0x00: which bone of the room (terminal%02d, wallterm%02d).</summary>
    public uint Slot00;
    /// <summary>+0x04: what it is: 0 to 7 as the server says, and 9.</summary>
    public int Kind04;
    /// <summary>+0x08: always 0.</summary>
    public int Field08;
}

/// <summary>Somebody who belongs to a room of a station (0x12C bytes).</summary>
public unsafe struct EnbStationPerson
{
    /// <summary>+0x00: which bone of the room (avatar%02d).</summary>
    public uint Slot00;
    /// <summary>+0x04.</summary>
    public int Field04;
    /// <summary>+0x08.</summary>
    public EnbHeapString Name08;
    /// <summary>+0x18: 0 nothing; 2 to 9 a trader, one for each of the eight booths.</summary>
    public int Role18;
    /// <summary>+0x1C: 0 to 3.</summary>
    public int Field1C;
    /// <summary>+0x20: the looks.</summary>
    public EnbAvatarData Looks20;

    /// <summary>006976C0: which booth stands beside a trader, 0 to 7; -1 for all others.</summary>
    public readonly int Booth => Role18 is > 1 and < 10 ? Role18 - 2 : -1;

    /// <summary>In 006987A0 (00698BB9).</summary>
    internal static EnbStationPerson* Create(EnbLoungeNpc* from, int role, int field1C)
    {
        var self = EnbRetailHeap.AllocateMemory<EnbStationPerson>();
        self->Slot00 = (uint)from->Field04;
        self->Field04 = from->Field08;
        self->Name08.Construct();
        self->Field1C = field1C;
        self->Role18 = role;
        self->Looks20 = from->Avatar;           // 004BED80, the copy constructor of the looks
        self->Looks20.Text.ConstructCopy(in from->Avatar.Text);
        self->Name08.Assign(from->Text14.CStr());
        return self;
    }

    /// <summary>In 00697AA0.</summary>
    internal static void Delete(EnbStationPerson* self)
    {
        self->Looks20.Destruct();
        self->Name08.Destruct();
        EnbRetailHeap.FreeMemory(self);
    }
}

/// <summary>A room of a station (0x54 bytes, constructor 00697720).</summary>
public unsafe struct EnbStationRoomInfo
{
    /// <summary>+0x00: 0 the hangar, 1 the main deck, 2 the lounge, 3 the bazaar, 4 the lounge of the players. The server has 2 and 3 the other way round.</summary>
    public uint Kind00;
    /// <summary>+0x04 .. +0x0C: a byte for each of the lowest nine bits of the server's flags: +0x06 the bar, +0x07 the tables, +0x0B another sign over the door.</summary>
    public fixed bool Has04[9];
    /// <summary>+0x10, +0x14.</summary>
    public int Field10, Field14;
    /// <summary>+0x18: three numbers.</summary>
    public fixed float Field18[3];
    /// <summary>+0x24: the places by their slot.</summary>
    public EnbHeapIntHashMap<nint> Places24;
    /// <summary>+0x3C: who belongs here, by the slot.</summary>
    public EnbHeapIntHashMap<nint> People3C;

    /// <summary>00697720(kind) (RET 4), with what 006987A0 puts in.</summary>
    internal static EnbStationRoomInfo* Create(uint kind, EnbLoungeEntry1C* from)
    {
        var self = EnbRetailHeap.AllocateMemory<EnbStationRoomInfo>();
        self->Kind00 = kind;
        self->Places24.Construct(0);
        self->People3C.Construct(0);
        for (int i = 0; i < 9; i++) self->Has04[i] = (from->Field04 >> i & 1) != 0;
        self->Field10 = from->Field08;
        self->Field14 = from->Field0C;
        for (int i = 0; i < 3; i++) self->Field18[i] = from->Field10[i];
        return self;
    }

    /// <summary>006980E0(slot) (RET 4): the place, or null.</summary>
    public readonly EnbStationPlace* FindPlace(uint slot) => (EnbStationPlace*)EnbStationInfo.In(Places24.Find(slot));

    /// <summary>00698150(slot) (RET 4): who belongs there, or null.</summary>
    public readonly EnbStationPerson* FindPerson(uint slot) => (EnbStationPerson*)EnbStationInfo.In(People3C.Find(slot));

    /// <summary>00697AA0 and the block: the places, the people and both maps.</summary>
    internal static void Delete(EnbStationRoomInfo* self)
    {
        for (var node = self->Places24.First(); node != null; node = self->Places24.Next(node)) EnbRetailHeap.FreeMemory((void*)node->Value);
        for (var node = self->People3C.First(); node != null; node = self->People3C.Next(node)) EnbStationPerson.Delete((EnbStationPerson*)node->Value);
        self->People3C.Destruct();
        self->Places24.Destruct();
        EnbRetailHeap.FreeMemory(self);
    }
}

/// <summary>What there is in a station (0x1C bytes, constructor 006981C0; sbase_info.cpp, 006976C0..0069AD30): its rooms, and in each the places and the people that belong there. The view of the station has it at +0x1B4, made of the packet 0x52
/// (006A0FD0), and lets go of it at its end; the rooms ask it for what stands at a bone. All of it lies on the retail heap. <para>Not as in retail: a room, a place or a person that is told a second time is freed; retail loses it. A new one for a
/// view that has one already is the view's to free, too.</para></summary>
public unsafe struct EnbStationInfo
{
    /// <summary>00B90E04: sbase_info.cpp.</summary>
    private const uint File = 0x00B90E04;
    private const uint NoRoomKind = 0x00B90EF8, NoPlaceKind = 0x00B90EBC, RoomIsNull = 0x00B90EB0, NoRoom = 0x00B90EA8;
    // "Starbase Info", and what is said there of the second one of a room, a place and a person.
    private const uint NoChannel = 0x00BDA908, Tag = 0x00B90DBC, SecondPlace = 0x00B90DCC, SecondPerson = 0x00B90E38, SecondRoom = 0x00B90E74;

    /// <summary>+0x00: the rooms by their kind.</summary>
    public EnbHeapIntHashMap<nint> Rooms00;
    /// <summary>+0x18: whose station it is.</summary>
    public int Field18;

    /// <summary>00698730(kind) (RET 4): the room, or null.</summary>
    public readonly EnbStationRoomInfo* FindRoom(uint kind) => (EnbStationRoomInfo*)In(Rooms00.Find(kind));

    internal static nint In(nint* found) => found != null ? *found : 0;

    // The jump tables 00698E24, 00698E60 and 00698EA4: false: none of the five.
    private static bool RoomKind(int told, out uint kind)
    {
        kind = told switch { 2 => 3, 3 => 2, _ => (uint)told };
        return kind <= 4;
    }

    /// <summary>BuildStarbaseDefinitionFromLoungeNpcPacket 006987A0(packet) (cdecl; raw): the rooms, then the places and the people in them. Left out and reported: a room of another kind (line 0x159), a place of another kind (0x168), a place or
    /// a person in a room of another kind (0x16B, 0x17B) or in one the packet does not have (0x16E, 0x17E; that room is reported once more at the end, 0xEB). Said in the log: a second place (0xA6) or person (0xB2) at a slot, which goes; of two rooms
    /// of a kind the second stays. (The line 0xEE, a second room of a kind, cannot be reached from here.)</summary>
    public static EnbStationInfo* Create(EnbLoungeNpcPacket* packet)
    {
        EnbHeapIntHashMap<nint> rooms = default;
        rooms.Construct(100);
        for (var from = packet->List10.First; from != packet->List10.Last; from++)
        {
            if (!RoomKind(from->Field00, out uint kind))
            {
                EnbRetailReport.ReportFailIfTriggered(NoRoomKind, File, 0x159);
                continue;
            }
            var room = EnbStationRoomInfo.Create(kind, from);
            var place = rooms.FindOrAdd(kind);
            if (*place != 0) EnbStationRoomInfo.Delete((EnbStationRoomInfo*)*place);
            *place = (nint)room;
        }
        for (var from = packet->List20.First; from != packet->List20.Last; from++) AddPlace(&rooms, from);
        for (var from = packet->Npcs.First; from != packet->Npcs.Last; from++) AddPerson(&rooms, from);

        var self = EnbRetailHeap.AllocateMemory<EnbStationInfo>();
        self->Rooms00.Construct(0);
        self->Field18 = packet->Field0C;
        for (var node = rooms.First(); node != null; node = rooms.Next(node))
        {
            var room = (EnbStationRoomInfo*)node->Value;
            if (room == null) EnbRetailReport.ReportFailIfTriggered(NoRoom, File, 0xEB);
            else if (self->FindRoom(room->Kind00) != null) EnbRetailReport.LogInfoMessage(NoChannel, Tag, File, 0xEE, SecondRoom, 0);
            else *self->Rooms00.FindOrAdd(room->Kind00) = (nint)room;
        }
        rooms.Destruct();
        return self;
    }

    // 0069890E..00698A89, with 00697E00.
    private static void AddPlace(EnbHeapIntHashMap<nint>* rooms, EnbLoungeEntry10* from)
    {
        if (from->Field08 is not (>= 0 and <= 7 or 9))
        {
            EnbRetailReport.ReportFailIfTriggered(NoPlaceKind, File, 0x168);
            return;
        }
        if (!RoomKind(from->Field00, out uint kind))
        {
            EnbRetailReport.ReportFailIfTriggered(NoRoomKind, File, 0x16B);
            return;
        }
        var room = (EnbStationRoomInfo*)*rooms->FindOrAdd(kind);
        if (room == null)
        {
            EnbRetailReport.ReportFailIfTriggered(RoomIsNull, File, 0x16E);
            return;
        }
        uint slot = (uint)from->Field04;
        if (room->FindPlace(slot) != null)
        {
            EnbRetailReport.LogInfoMessage(NoChannel, Tag, File, 0xA6, SecondPlace, 0);
            return;
        }
        var place = EnbRetailHeap.AllocateMemory<EnbStationPlace>();
        *place = new EnbStationPlace { Slot00 = slot, Kind04 = from->Field08 };
        *room->Places24.FindOrAdd(slot) = (nint)place;
    }

    // 00698AB2..00698CA6, with 00697F70. The tables 00698E74 and 00698E94.
    private static void AddPerson(EnbHeapIntHashMap<nint>* rooms, EnbLoungeNpc* from)
    {
        if (!RoomKind(from->Field00, out uint kind))
        {
            EnbRetailReport.ReportFailIfTriggered(NoRoomKind, File, 0x17B);
            return;
        }
        var room = (EnbStationRoomInfo*)*rooms->FindOrAdd(kind);
        if (room == null)
        {
            EnbRetailReport.ReportFailIfTriggered(RoomIsNull, File, 0x17E);
            return;
        }
        uint slot = (uint)from->Field04;
        if (room->FindPerson(slot) != null)
        {
            EnbRetailReport.LogInfoMessage(NoChannel, Tag, File, 0xB2, SecondPerson, 0);
            return;
        }
        int role = from->Field0C is >= 0 and <= 7 ? from->Field0C + 2 : 0;
        *room->People3C.FindOrAdd(slot) = (nint)EnbStationPerson.Create(from, role, from->Field10 is >= 1 and <= 3 ? from->Field10 : 0);
    }

    /// <summary>00698370 and the block (0069B0C0): the rooms with all that is in them.</summary>
    public static void Delete(EnbStationInfo* self)
    {
        for (var node = self->Rooms00.First(); node != null; node = self->Rooms00.Next(node)) EnbStationRoomInfo.Delete((EnbStationRoomInfo*)node->Value);
        self->Rooms00.Destruct();
        EnbRetailHeap.FreeMemory(self);
    }
}
