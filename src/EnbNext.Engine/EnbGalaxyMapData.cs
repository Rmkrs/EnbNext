using System.Numerics;
using EnbNext.Net7.Retail;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

// What the server sends of the galaxy (common/galaxy_map.cpp 00BA97D4, galaxy_map.h 00BA9770), all of it on the retail heap. A starbase has a class in retail too (0x28 bytes, 00B08C04,
// with its table at +0x5C of the map), but nothing makes one: 00838C20 and 00837650 are reached by nothing, so neither is ported. Nor are the writers (vt+0x10 of an entry),
// which nothing of the client calls, the look-ups 00837970, 00837A50 and 00837B30, and vt+4 of the map 00836740, which empties it as its destructor does and which no use of the client's
// map (+0x12A0) calls.

/// <summary>The table of an entry: 00B08B74 of the base, 00B08B44 a system, 00B08BA4 a sector, 00B08BD4 a gate.</summary>
public unsafe struct EnbGalaxyMapEntryVt
{
    /// <summary>+0 and +4.</summary>
    public EnbHeapRefCountClassVt Base;
    /// <summary>+0xC (buffer): the entry read from a packet. A field that is not all there keeps the rest of what it was, as in retail: the systems of the installed GalaxyMap.dat end
    /// with one byte of the four of the name's side. False: it has no text (<see cref="EnbGalaxyMapEntry.ReadName"/>).</summary>
    public delegate*<EnbGalaxyMapEntry*, EnbByteBuffer*, bool> Read;
    /// <summary>+0x14, +0x18, +0x1C in one: which of the three answers itself (retail's others answer null).</summary>
    public EnbGalaxyMapKind Kind;
    /// <summary>+0x24: the number it is found by.</summary>
    public delegate*<EnbGalaxyMapEntry*, uint> GetHashId;
}

/// <summary>What an entry is.</summary>
public enum EnbGalaxyMapKind
{
    /// <summary>vt+0x14 answers.</summary>
    System,
    /// <summary>vt+0x18 answers.</summary>
    Sector,
    /// <summary>vt+0x1C answers.</summary>
    Gate,
}

/// <summary>The base of an entry (0xC bytes).</summary>
public unsafe struct EnbGalaxyMapEntry
{
    /// <summary>NOT_IN_GALAXY_MAP.</summary>
    public const int NotInMap = -1;

    /// <summary>+0, +4.</summary>
    public EnbHeapRefCountClass Base;
    /// <summary>+8: its place in the map's list.</summary>
    public int Id08;

    internal readonly EnbGalaxyMapEntryVt* Vt => (EnbGalaxyMapEntryVt*)Base.Vt;

    internal static void Construct(EnbGalaxyMapEntry* self, EnbGalaxyMapEntryVt* table)
    {
        self->Id08 = NotInMap;
        self->Base.RefCount = 1;
        self->Base.Vt = &table->Base;
    }

    /// <summary>00837D50: one that says it is in a map is reported ("!Is_In_Galaxy_Map()" 00BA99EC, line 0xA1).</summary>
    internal static void Destruct(EnbGalaxyMapEntry* self)
    {
        if (self->Id08 != NotInMap) EnbRetailReport.ReportAssertionFailure(0x00BA99EC, EnbGalaxyMapData.HeaderFile, 0xA1);
    }

    internal static EnbGalaxyMapEntryVt* MakeTable(Type owner, EnbGalaxyMapKind kind, delegate*<EnbHeapRefCountClass*, byte, void*> delete,
        delegate*<EnbGalaxyMapEntry*, EnbByteBuffer*, bool> read, delegate*<EnbGalaxyMapEntry*, uint> hash)
    {
        var table = EnbRetailHeap.StaticTable<EnbGalaxyMapEntryVt>(owner);
        table->Base.DeleteThis = &EnbHeapRefCountClass.DeleteThis;
        table->Base.ScalarDeletingDestructor = delete;
        table->Read = read;
        table->Kind = kind;
        table->GetHashId = hash;
        return table;
    }

    /// <summary>008381D0..0083829E (and in the sector): the text up to its 0. None at all: false. Retail reads through a null pointer past the end, and at the end takes one
    /// character that the block happens to hold (004AAE90).</summary>
    internal static bool ReadName(EnbByteBuffer* from, EnbHeapString* to)
    {
        if (from->Position >= from->Length) return false;
        byte* text = from->ReadCString();
        if (text == null) return false;
        to->Assign(text);
        EnbRetailHeap.FreeMemory(text);
        return true;
    }
}

/// <summary>A system (0x40 bytes, vtable 00B08B44).</summary>
public unsafe struct EnbGalaxyMapSystem
{
    private static readonly EnbGalaxyMapEntryVt* s_table = EnbGalaxyMapEntry.MakeTable(typeof(EnbGalaxyMapSystem), EnbGalaxyMapKind.System, &Delete, &Read, &GetHashId);

    /// <summary>+0..+8.</summary>
    public EnbGalaxyMapEntry Entry;
    /// <summary>+0xC.</summary>
    public uint HashId0C;
    /// <summary>+0x10.</summary>
    public EnbHeapString Name10;
    /// <summary>+0x20 and +0x2C. Retail's constructor leaves both as the memory was; 0 here until they are read.</summary>
    public Vector3 Colour20, Position2C;
    /// <summary>+0x38.</summary>
    public float Scale38;
    /// <summary>+0x3C: on which side of it its name is.</summary>
    public int NameSide3C;

    /// <summary>00837C70.</summary>
    public static EnbGalaxyMapSystem* New()
    {
        var self = EnbRetailHeap.AllocateMemory<EnbGalaxyMapSystem>();
        EnbGalaxyMapEntry.Construct(&self->Entry, s_table);
        self->HashId0C = uint.MaxValue;
        self->Name10.Construct();
        self->Colour20 = self->Position2C = default;
        self->Scale38 = 1f;
        self->NameSide3C = 3;
        return self;
    }

    // 00837F50 over 00837F80.
    private static void* Delete(EnbHeapRefCountClass* counted, byte flags)
    {
        var self = (EnbGalaxyMapSystem*)counted;
        self->Name10.Destruct();
        EnbGalaxyMapEntry.Destruct(&self->Entry);
        if ((flags & 1) != 0) EnbRetailHeap.FreeMemory(self);
        return self;
    }

    // 008381B0
    private static bool Read(EnbGalaxyMapEntry* entry, EnbByteBuffer* from)
    {
        var self = (EnbGalaxyMapSystem*)entry;
        from->Read(&self->Entry.Id08, 4);
        from->Read(&self->HashId0C, 4);
        if (!EnbGalaxyMapEntry.ReadName(from, &self->Name10)) return false;
        from->Read(&self->Colour20, 0xC);
        from->Read(&self->Position2C, 0xC);
        from->Read(&self->Scale38, 4);
        from->Read(&self->NameSide3C, 4);
        return true;
    }

    private static uint GetHashId(EnbGalaxyMapEntry* self) => ((EnbGalaxyMapSystem*)self)->HashId0C; // 00837EA0
}

/// <summary>A sector (0x34 bytes, vtable 00B08BA4).</summary>
public unsafe struct EnbGalaxyMapSector
{
    private static readonly EnbGalaxyMapEntryVt* s_table = EnbGalaxyMapEntry.MakeTable(typeof(EnbGalaxyMapSector), EnbGalaxyMapKind.Sector, &Delete, &Read, &GetHashId);

    /// <summary>+0..+8.</summary>
    public EnbGalaxyMapEntry Entry;
    /// <summary>+0xC.</summary>
    public uint HashId0C;
    /// <summary>+0x10: the system it belongs to.</summary>
    public uint SystemHashId10;
    /// <summary>+0x14.</summary>
    public EnbHeapString Name14;
    /// <summary>+0x24: what it is (vt+8 answers it).</summary>
    public int Type24;
    /// <summary>+0x28: from its system. Left as the memory was by retail's constructor; 0 here until it is read.</summary>
    public Vector3 Position28;

    /// <summary>008383B0.</summary>
    public static EnbGalaxyMapSector* New()
    {
        var self = EnbRetailHeap.AllocateMemory<EnbGalaxyMapSector>();
        EnbGalaxyMapEntry.Construct(&self->Entry, s_table);
        self->HashId0C = self->SystemHashId10 = uint.MaxValue;
        self->Name14.Construct();
        self->Type24 = -1;
        self->Position28 = default;
        return self;
    }

    // 008384F0 over 00838520.
    private static void* Delete(EnbHeapRefCountClass* counted, byte flags)
    {
        var self = (EnbGalaxyMapSector*)counted;
        self->Name14.Destruct();
        EnbGalaxyMapEntry.Destruct(&self->Entry);
        if ((flags & 1) != 0) EnbRetailHeap.FreeMemory(self);
        return self;
    }

    // 00838780
    private static bool Read(EnbGalaxyMapEntry* entry, EnbByteBuffer* from)
    {
        var self = (EnbGalaxyMapSector*)entry;
        from->Read(&self->Entry.Id08, 4);
        from->Read(&self->HashId0C, 4);
        from->Read(&self->SystemHashId10, 4);
        if (!EnbGalaxyMapEntry.ReadName(from, &self->Name14)) return false;
        from->Read(&self->Type24, 4);
        from->Read(&self->Position28, 0xC);
        return true;
    }

    private static uint GetHashId(EnbGalaxyMapEntry* self) => ((EnbGalaxyMapSector*)self)->HashId0C; // 00838460
}

/// <summary>The way between two sectors (0x18 bytes, vtable 00B08BD4).</summary>
public unsafe struct EnbGalaxyMapGate
{
    private static readonly EnbGalaxyMapEntryVt* s_table = EnbGalaxyMapEntry.MakeTable(typeof(EnbGalaxyMapGate), EnbGalaxyMapKind.Gate, &Delete, &Read, &GetHashId);

    /// <summary>+0..+8.</summary>
    public EnbGalaxyMapEntry Entry;
    /// <summary>+0xC and +0x10: the two sectors.</summary>
    public uint SectorHashId0C, SectorHashId10;
    /// <summary>+0x14: 00AECC44, 0.</summary>
    public float Value14;

    /// <summary>00838970.</summary>
    public static EnbGalaxyMapGate* New()
    {
        var self = EnbRetailHeap.AllocateMemory<EnbGalaxyMapGate>();
        EnbGalaxyMapEntry.Construct(&self->Entry, s_table);
        self->SectorHashId0C = self->SectorHashId10 = 0;
        self->Value14 = 0f;
        return self;
    }

    // 00838AA0
    private static void* Delete(EnbHeapRefCountClass* counted, byte flags)
    {
        var self = (EnbGalaxyMapGate*)counted;
        EnbGalaxyMapEntry.Destruct(&self->Entry);
        if ((flags & 1) != 0) EnbRetailHeap.FreeMemory(self);
        return self;
    }

    // 00838B80
    private static bool Read(EnbGalaxyMapEntry* entry, EnbByteBuffer* from)
    {
        var self = (EnbGalaxyMapGate*)entry;
        from->Read(&self->Entry.Id08, 4);
        from->Read(&self->SectorHashId0C, 4);
        from->Read(&self->SectorHashId10, 4);
        self->Value14 = 0f;
        return true;
    }

    private static uint GetHashId(EnbGalaxyMapEntry* self) => (uint)self->Id08; // 00838A20: its place in the list
}

/// <summary>The galaxy (GalaxyMap, 0x78 bytes, vtable 00B08B38), the base of the client's own (007A4830): every entry by its number, and each kind by its hash. Each entry is counted by both.</summary>
public unsafe struct EnbGalaxyMapData
{
    /// <summary>00BA97D4 galaxy_map.cpp and 00BA9770 galaxy_map.h.</summary>
    internal const uint SourceFile = 0x00BA97D4, HeaderFile = 0x00BA9770;

    /// <summary>Not in retail: the installed map has about three hundred entries; a number from the server above this would only take memory.</summary>
    public const int MostEntries = 0x10000;

    /// <summary>+4: AllData, by number; a null for a number that nothing has.</summary>
    public EnbHeapVector<nint> AllData04;
    /// <summary>+0x14, +0x2C, +0x44.</summary>
    public EnbUInt32PointerMap Systems14, Sectors2C, Gates44;
    /// <summary>+0x74: MaxDataObjects, how many numbers the server says there are.</summary>
    public int MaxDataObjects74;

    /// <summary>00835DD0.</summary>
    public static void Construct(EnbGalaxyMapData* self)
    {
        self->AllData04.Construct();
        EnbUInt32PointerMap.Construct(&self->Systems14);
        EnbUInt32PointerMap.Construct(&self->Sectors2C);
        EnbUInt32PointerMap.Construct(&self->Gates44);
        self->MaxDataObjects74 = 0;
    }

    /// <summary>00836240: every entry is told that it is in no map (one that says so already is reported: "GalaxyMapID != NOT_IN_GALAXY_MAP" 00BA9748, line 0xB9) and let go, then those of
    /// the tables.</summary>
    public static void Destruct(EnbGalaxyMapData* self)
    {
        foreach (ref nint slot in self->AllData04.Entries)
        {
            if (slot == 0) continue;
            var entry = (EnbGalaxyMapEntry*)slot;
            LeaveMap(entry);
            EnbHeapRefCountClass.ReleaseRef(&entry->Base);
            slot = 0;
        }
        self->AllData04.Destruct();
        Release(&self->Systems14);
        Release(&self->Sectors2C);
        Release(&self->Gates44);
    }

    private static void Release(EnbUInt32PointerMap* map)
    {
        for (var bucket = map->Begin; bucket != map->End; bucket++)
            for (var node = *bucket; node != null; node = node->Next)
                if (node->Value != null) EnbHeapRefCountClass.ReleaseRef((EnbHeapRefCountClass*)node->Value);
        map->Destruct();
    }

    private static void LeaveMap(EnbGalaxyMapEntry* entry)
    {
        if (entry->Id08 == EnbGalaxyMapEntry.NotInMap) EnbRetailReport.ReportAssertionFailure(0x00BA9748, HeaderFile, 0xB9);
        entry->Id08 = EnbGalaxyMapEntry.NotInMap;
    }

    // Not in retail.
    internal static void Refuse(string what)
        => EnbRetailReport.LogErrorMessage(0x00BDA908, 0x00B750D4, SourceFile, 0, 0x00B750E0, System.Text.Encoding.ASCII.GetBytes(what));

    /// <summary>008365C0(buffer) (thunk, RET 4; raw): how many numbers there are; the list gets as long, never shorter. A count that is not there, below 0 or senseless is reported and changes
    /// nothing: false.</summary>
    public static bool ReadCount(EnbGalaxyMapData* self, EnbByteBuffer* from)
    {
        int count;
        if (from->Read(&count, 4) != 4 || (uint)count > MostEntries)
        {
            Refuse("a galaxy map without a sane count of entries");
            return false;
        }
        self->MaxDataObjects74 = count;
        Lengthen(self, count);
        return true;
    }

    // resize 00839E80, longer only
    private static void Lengthen(EnbGalaxyMapData* self, int count)
    {
        int more = count - self->AllData04.Count;
        if (more > 0) self->AllData04.AppendCopies(0, more);
    }

    /// <summary>00836960(entry) (thunk, RET 4; raw): the entry into its place, counted. One without a number gets the next. A number not below the count raises it, reported ("(int)id &gt;=
    /// MaxDataObjects" 00BA97B4, line 0x62); the list grows to twice the number and 2. A place that is taken is reported ("AllData[id] == 0" 00BA97A0, line 0x6A), and its entry let go.
    /// A senseless number is reported, false: not in retail, which asks for all the memory or writes in front of the list.</summary>
    private static bool Add(EnbGalaxyMapData* self, EnbGalaxyMapEntry* entry)
    {
        int id = entry->Id08;
        if (id == EnbGalaxyMapEntry.NotInMap) id = self->MaxDataObjects74;
        if ((uint)id >= MostEntries)
        {
            Refuse("an entry of the galaxy map with a senseless number");
            entry->Id08 = EnbGalaxyMapEntry.NotInMap;
            return false;
        }
        if (entry->Id08 == EnbGalaxyMapEntry.NotInMap)
        {
            self->MaxDataObjects74 = id + 1;
            entry->Id08 = id;
        }
        if (id >= self->MaxDataObjects74)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00BA97B4, SourceFile, 0x62);
            self->MaxDataObjects74 = id + 1;
        }
        if (id >= self->AllData04.Count) Lengthen(self, id * 2 + 2);
        ref nint slot = ref self->AllData04[id];
        if (slot != 0) EnbRetailReport.ReportAssertionFailure(0x00BA97A0, SourceFile, 0x6A);
        EnbHeapRefCountClass.AddRef(&entry->Base);
        if (slot != 0) EnbHeapRefCountClass.ReleaseRef((EnbHeapRefCountClass*)slot);
        slot = (nint)entry;
        return true;
    }

    /// <summary>00836F30, 00837190 and 008373F0(entry) (thunks, RET 4; raw of the first): a system, a sector or a gate into the list and into its table, counted by both. None ("!system"
    /// 00BA990C, line 0x9F; "!sector" 00B9E8E8, 0xA9; "!gate" 00BA9990, 0xB3) and one whose hash is there already (00BA98CC, 0xA0; 00BA9918, 0xAA; 00BA9958, 0xB4) are reported and not
    /// taken. The table is asked for a gate before the gate has a number, as in retail.</summary>
    public static void Add(EnbGalaxyMapData* self, EnbGalaxyMapSystem* system) => Add(self, (EnbGalaxyMapEntry*)system, &self->Systems14, 0x00BA990C, 0x00BA98CC, 0x9F);

    /// <inheritdoc cref="Add(EnbGalaxyMapData*, EnbGalaxyMapSystem*)"/>
    public static void Add(EnbGalaxyMapData* self, EnbGalaxyMapSector* sector) => Add(self, (EnbGalaxyMapEntry*)sector, &self->Sectors2C, 0x00B9E8E8, 0x00BA9918, 0xA9);

    /// <inheritdoc cref="Add(EnbGalaxyMapData*, EnbGalaxyMapSystem*)"/>
    public static void Add(EnbGalaxyMapData* self, EnbGalaxyMapGate* gate) => Add(self, (EnbGalaxyMapEntry*)gate, &self->Gates44, 0x00BA9990, 0x00BA9958, 0xB3);

    private static void Add(EnbGalaxyMapData* self, EnbGalaxyMapEntry* entry, EnbUInt32PointerMap* table, uint missing, uint twice, int line)
    {
        if (entry == null)
        {
            EnbRetailReport.ReportFailIfTriggered(missing, SourceFile, line);
            return;
        }
        if (table->Find(entry->Vt->GetHashId(entry)) != null)
        {
            EnbRetailReport.ReportFailIfTriggered(twice, SourceFile, line + 1);
            return;
        }
        if (!Add(self, entry)) return;
        var node = table->Insert(entry->Vt->GetHashId(entry), null);
        EnbHeapRefCountClass.AddRef(&entry->Base);
        if (node->Value != null) EnbHeapRefCountClass.ReleaseRef((EnbHeapRefCountClass*)node->Value);
        node->Value = entry;
    }

    /// <summary>00836B70(number) (thunk, RET 4; raw): that entry out of its table and out of the list. A number there is not ("id &gt;= AllData.size()" 00BA98B0, line 0x70), one that nothing
    /// has ("!data" 00B8A474, 0x73) and one that is not in its table (00BA9894, 0x78; 00BA9874, 0x80; 00BA9858, 0x88) are reported and nothing changes.</summary>
    public static void Remove(EnbGalaxyMapData* self, uint id)
    {
        if (id >= (uint)self->AllData04.Count)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00BA98B0, SourceFile, 0x70);
            return;
        }
        var entry = (EnbGalaxyMapEntry*)self->AllData04[(int)id];
        if (entry == null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B8A474, SourceFile, 0x73);
            return;
        }
        EnbHeapRefCountClass.AddRef(&entry->Base);
        var (table, missing, line) = entry->Vt->Kind switch
        {
            EnbGalaxyMapKind.System => ((nint)(&self->Systems14), 0x00BA9894u, 0x78),
            EnbGalaxyMapKind.Sector => ((nint)(&self->Sectors2C), 0x00BA9874u, 0x80),
            _ => ((nint)(&self->Gates44), 0x00BA9858u, 0x88),
        };
        uint hash = entry->Vt->GetHashId(entry);
        var node = ((EnbUInt32PointerMap*)table)->Find(hash);
        if (node == null)
        {
            EnbRetailReport.ReportFailIfTriggered(missing, SourceFile, line);
            EnbHeapRefCountClass.ReleaseRef(&entry->Base);
            return;
        }
        var held = (EnbHeapRefCountClass*)node->Value;
        ((EnbUInt32PointerMap*)table)->Erase(hash);
        EnbHeapRefCountClass.ReleaseRef(held);
        ref nint slot = ref self->AllData04[(int)id];
        EnbHeapRefCountClass.ReleaseRef((EnbHeapRefCountClass*)slot);
        slot = 0;
        LeaveMap(entry);
        EnbHeapRefCountClass.ReleaseRef(&entry->Base);
    }

    /// <summary>008378B0(number): the entry, not counted; null where nothing is and past the end.</summary>
    public static EnbGalaxyMapEntry* Get(EnbGalaxyMapData* self, uint id) => id < (uint)self->AllData04.Count ? (EnbGalaxyMapEntry*)self->AllData04[(int)id] : null;
}
