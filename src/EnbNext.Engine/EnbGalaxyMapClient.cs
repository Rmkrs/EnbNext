using System.Numerics;
using EnbNext.Engine.Packets;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The client's galaxy (the sclient's +0x12A0; galaxy_map_client.cpp 00B9E8A0, 0xCC bytes, vtable 00B057E8): what the server sent of it, where the player is, which sectors are known,
/// and how the map is laid out (galaxy_map_c.ini). It lies on the retail heap and lives as long as the sclient. The packet 0x97 changes it (0073AC60), the galaxy map shows it.</summary>
public unsafe struct EnbGalaxyMapClient
{
    private const uint File = 0x00B9E8A0, VersionText = 0x00B9E8DC, ClientText = 0x00B76408;

    /// <summary>+0..+0x74.</summary>
    public EnbGalaxyMapData Data;
    /// <summary>+0x78: goes up with each packet that changes something; 0 until the place is known.</summary>
    public int Version78;
    /// <summary>+0x7C: how often the place came.</summary>
    public int Place7C;
    /// <summary>+0x80: a bit for each number: the sector is known. None until the server says.</summary>
    public EnbBitSet* Known80;
    /// <summary>+0x84: "Size" of [GalaxyMap], 100.</summary>
    public int Size84;
    /// <summary>+0x88 and +0x8C: "SystemPosScale" and "SectorPosScale", 1.</summary>
    public float SystemScale88, SectorScale8C;
    /// <summary>+0x90 and +0x94: "GalaxyShiftX" and "GalaxyShiftY", 0.</summary>
    public Vector2 Shift90;
    /// <summary>+0x98: the option "Galaxymap_Show_All".</summary>
    public bool ShowsAll98;
    /// <summary>+0x9C, +0xAC and +0xBC: the three texts of the place: the system, the sector and where in it.</summary>
    public EnbHeapString System9C, SectorAC, PlaceBC;

    /// <summary>ConstructClientSubsystem12A0 007A4830. The option "Galaxymap_Show_All" (00B9E840) is asked by the caller, who writes it back before <see cref="Destruct"/> (007A49A0), until the
    /// options are ported.</summary>
    public static void Construct(EnbGalaxyMapClient* self, bool showsAll)
    {
        EnbGalaxyMapData.Construct(&self->Data);
        self->Version78 = self->Place7C = 0;
        self->Known80 = null;
        self->Size84 = 100;
        self->SystemScale88 = self->SectorScale8C = 1f;
        self->Shift90 = Vector2.Zero;
        self->System9C.Construct();
        self->SectorAC.Construct();
        self->PlaceBC.Construct();
        self->ShowsAll98 = showsAll;
        LoadLayout(self);
    }

    /// <summary>007A49A0: the texts and the base. Retail does not free the bits of the known sectors (+0x80); they are freed here.</summary>
    public static void Destruct(EnbGalaxyMapClient* self)
    {
        self->PlaceBC.Destruct();
        self->SectorAC.Destruct();
        self->System9C.Destruct();
        FreeKnown(self);
        EnbGalaxyMapData.Destruct(&self->Data);
    }

    private static void FreeKnown(EnbGalaxyMapClient* self)
    {
        if (self->Known80 == null) return;
        self->Known80->Destruct();
        EnbRetailHeap.FreeMemory(self->Known80);
        self->Known80 = null;
    }

    /// <summary>007A4B10: [GalaxyMap] (00B8CF94) of galaxy_map_c.ini (00B90880); what it does not have stays as it is.</summary>
    public static void LoadLayout(EnbGalaxyMapClient* self)
    {
        using var ini = new EnbIniClass();
        ini.LoadFile(EnbGameFiles.Factory, "galaxy_map_c.ini");
        self->Size84 = ini.GetInt("GalaxyMap"u8, "Size"u8, self->Size84);
        self->SystemScale88 = ini.GetFloat("GalaxyMap"u8, "SystemPosScale"u8, self->SystemScale88);
        self->SectorScale8C = ini.GetFloat("GalaxyMap"u8, "SectorPosScale"u8, self->SectorScale8C);
        self->Shift90.X = ini.GetFloat("GalaxyMap"u8, "GalaxyShiftX"u8, self->Shift90.X);
        self->Shift90.Y = ini.GetFloat("GalaxyMap"u8, "GalaxyShiftY"u8, self->Shift90.Y);
    }

    /// <summary>The body of the packet 0x97 as its handler 0073AC60 gives it out by its type: 2 some are gone, 3 which are known, 4 the place, 5 a system, 6, 7, 8 and 11 a sector, 9 a gate. Another
    /// type is reported (00B6F5E0, cpacket_process.cpp 00B953F0, line 0x957).</summary>
    public static void Apply(EnbGalaxyMapClient* self, EnbClientBase? client, int type, EnbByteBuffer* from)
    {
        switch (type)
        {
            case 2: Remove(self, from); break;
            case 3: SetKnown(self, from); break;
            case 4: SetPlace(self, client, from); break;
            case 5: AddSystem(self, from); break;
            case 6 or 7 or 8 or 0xB: AddSector(self, from); break;
            case 9: AddGate(self, from); break;
            default: EnbRetailReport.ReportAssertionFailure(0x00B6F5E0, 0x00B953F0, 0x957); break;
        }
    }

    /// <summary>007A4C50(client, buffer) (thunk, RET 8; raw): the place (a channel, the three texts and the count of numbers), answered with the packet 0x98 of type 0: which numbers the client has.
    /// The version starts at 1 again. No client: reported (line 0x55). One that is cut off is reported and changes nothing after the part that is missing: not in retail, which reads through a
    /// null text.</summary>
    public static void SetPlace(EnbGalaxyMapClient* self, EnbClientBase? client, EnbByteBuffer* from)
    {
        if (client is null)
        {
            EnbRetailReport.ReportFailIfTriggered(ClientText, File, 0x55);
            return;
        }
        int channel = 0;
        from->Read(&channel, 4);
        if (!EnbGalaxyMapEntry.ReadName(from, &self->System9C) || !EnbGalaxyMapEntry.ReadName(from, &self->SectorAC) || !EnbGalaxyMapEntry.ReadName(from, &self->PlaceBC))
        {
            EnbGalaxyMapData.Refuse("a place on the galaxy map without its texts");
            return;
        }
        if (!EnbGalaxyMapData.ReadCount(&self->Data, from)) return;
        int count = self->Data.MaxDataObjects74;
        EnbBitSet here = default;
        here.Construct((uint)count);
        for (uint i = 0; i < (uint)count; i++)
            if (EnbGalaxyMapData.Get(&self->Data, i) != null) here.Set(i);
        EnbByteBuffer body = default;
        body.Construct(0x400, 0x400);
        int bytes = (int)here.ByteCount;
        body.Append(&bytes, 4);
        body.Append(here.Bytes, bytes);
        Send(self, client, 0, &body, channel);
        self->Version78 = 1;
        self->Place7C++;
        body.Destruct();
        here.Destruct();
    }

    private static void Send(EnbGalaxyMapClient* self, EnbClientBase client, int type, EnbByteBuffer* body, int channel)
    {
        EnbGalaxyMapSentPacket packet;
        EnbGalaxyMapSentPacket.Construct(&packet, type, body, channel, self->ShowsAll98);
        client.SendPacket(&packet.Base);
        EnbGalaxyMapSentPacket.Destruct(&packet);
    }

    /// <summary>007A4FC0, 007A50A0 and 007A5180(buffer) (thunks, RET 4): one entry more. Not in retail: one without its text is reported and not taken.</summary>
    private static void AddSystem(EnbGalaxyMapClient* self, EnbByteBuffer* from)
    {
        var system = EnbGalaxyMapSystem.New();
        if (Read(&system->Entry, from)) EnbGalaxyMapData.Add(&self->Data, system);
        Changed(self, 0x8B);
        EnbHeapRefCountClass.ReleaseRef(&system->Entry.Base);
    }

    private static void AddSector(EnbGalaxyMapClient* self, EnbByteBuffer* from)
    {
        var sector = EnbGalaxyMapSector.New();
        if (Read(&sector->Entry, from)) EnbGalaxyMapData.Add(&self->Data, sector);
        Changed(self, 0x95);
        EnbHeapRefCountClass.ReleaseRef(&sector->Entry.Base);
    }

    private static void AddGate(EnbGalaxyMapClient* self, EnbByteBuffer* from)
    {
        var gate = EnbGalaxyMapGate.New();
        if (Read(&gate->Entry, from)) EnbGalaxyMapData.Add(&self->Data, gate);
        Changed(self, 0x9F);
        EnbHeapRefCountClass.ReleaseRef(&gate->Entry.Base);
    }

    private static bool Read(EnbGalaxyMapEntry* entry, EnbByteBuffer* from)
    {
        if (entry->Vt->Read(entry, from)) return true;
        entry->Id08 = EnbGalaxyMapEntry.NotInMap;
        EnbGalaxyMapData.Refuse("an entry of the galaxy map without its text");
        return false;
    }

    // A change before the place is known is reported ("Version" 00B9E8DC) and counts.
    private static void Changed(EnbGalaxyMapClient* self, int line)
    {
        if (self->Version78 == 0) EnbRetailReport.ReportAssertionFailure(VersionText, File, line);
        self->Version78++;
    }

    /// <summary>007A5260(buffer) (thunk, RET 4; raw): the numbers in the rest of the buffer are taken out, four bytes each.</summary>
    private static void Remove(EnbGalaxyMapClient* self, EnbByteBuffer* from)
    {
        uint id = 0;
        for (uint left = (uint)from->Length >> 2; left != 0; left--)
        {
            from->Read(&id, 4);
            EnbGalaxyMapData.Remove(&self->Data, id);
        }
        Changed(self, 0xAC);
    }

    /// <summary>007A52F0(buffer) (thunk, RET 4; raw): the bits of the known sectors are all of the buffer, from its start. None at all is reported by the bits (004A4870, line 0x1C) and is one byte.</summary>
    private static void SetKnown(EnbGalaxyMapClient* self, EnbByteBuffer* from)
    {
        FreeKnown(self);
        self->Known80 = EnbRetailHeap.AllocateMemory<EnbBitSet>();
        self->Known80->Construct(from->Data, from->Length);
        from->MovePosition(from->Length);
        Changed(self, 0xBD);
    }

    /// <summary>007A5400(sector) (thunk, RET 4; raw): the player knows it. None: reported ("!sector" 00B9E8E8, line 0xC6), false. A number that the server's bits do not have is reported by them
    /// (004A4AA0) in retail, which then reads behind them; false here, and only a sector that came after the bits has one.</summary>
    public static bool Knows(EnbGalaxyMapClient* self, EnbGalaxyMapSector* sector)
    {
        if (sector == null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B9E8E8, File, 0xC6);
            return false;
        }
        if (self->Known80 == null) return false;
        uint id = (uint)sector->Entry.Id08;
        return id < self->Known80->BitCount && self->Known80->IsSet(id);
    }

    /// <summary>007A5470(place) (thunk, RET 8; raw): where a system is on the map: its x and y times <see cref="SystemScale88"/> and moved.</summary>
    public static Vector3 PlaceOfSystem(EnbGalaxyMapClient* self, Vector3 place)
        => new((float)(place.X * self->SystemScale88) + self->Shift90.X, (float)(place.Y * self->SystemScale88) + self->Shift90.Y, place.Z);

    /// <summary>007A54F0(place) (thunk, RET 8; raw): where a sector is from its system.</summary>
    public static Vector3 PlaceOfSector(EnbGalaxyMapClient* self, Vector3 place) => new(place.X * self->SectorScale8C, place.Y * self->SectorScale8C, place.Z);

    /// <summary>007A5540(client) (thunk, RET 4; raw): the whole galaxy or only what is known, turned over; the server hears of it with the packet 0x98 of type 1, without a body, on the channel of
    /// the player (+0x1138). Answers which it is now. No client: reported (line 0xE0), and it stays.</summary>
    public static bool ToggleShowsAll(EnbGalaxyMapClient* self, EnbClientBase? client, int channel1138)
    {
        if (client is null)
        {
            EnbRetailReport.ReportFailIfTriggered(ClientText, File, 0xE0);
            return self->ShowsAll98;
        }
        self->ShowsAll98 = !self->ShowsAll98;
        EnbByteBuffer body = default;
        body.Construct(0x400, 0x400);
        Send(self, client, 1, &body, channel1138);
        body.Destruct();
        return self->ShowsAll98;
    }
}
