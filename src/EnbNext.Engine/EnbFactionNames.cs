using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>What the factions are called (cfaction_database.cpp 00BA12F8; the map 00BE8B08): cfaction_t.ini has a section for each, its key, with "Name" and "Description". Retail
/// counts who uses it (00BE8B24, 007E4BE0 and 007E4F00) and reads the file at the first; here it is read at the first question and stays.</summary>
public static unsafe class EnbFactionNames
{
    /// <summary>00BA12F8: cfaction_database.cpp.</summary>
    private const uint File = 0x00BA12F8;

    // Behind the key in a node (0x34 bytes): +0x14 the name, +0x24 the description.
    private struct Names
    {
        public EnbHeapString Name00;
        public EnbHeapString Description10;
    }

    private static EnbHeapStringMap<Names>* s_map;
    private static bool s_loaded;
    /// <summary>00BE8AF8: an empty text.</summary>
    private static readonly EnbHeapString* s_none = NewNone();

    private static EnbHeapString* NewNone()
    {
        var none = (EnbHeapString*)System.Runtime.CompilerServices.RuntimeHelpers.AllocateTypeAssociatedMemory(typeof(EnbFactionNames), sizeof(EnbHeapString));
        none->Construct();
        return none;
    }

    /// <summary>LoadFactionCatalogFromIni 007E4BE0: every section; a name or a description that is not there is the key.</summary>
    private static void Load()
    {
        s_loaded = true;
        if (s_map == null) s_map = EnbHeapStringMap<Names>.NewStatic(typeof(Names));
        using var ini = new EnbIniClass();
        ini.LoadFile(EnbClientGameObject.Files!, "cfaction_t.ini");
        for (var node = ini.FirstSection; node is { } section; node = section.Next)
        {
            var key = section.Name;
            var names = s_map->FindOrAdd(key);
            Take(&names->Name00, section, "Name"u8, key);
            Take(&names->Description10, section, "Description"u8, key);
        }
    }

    private static void Take(EnbHeapString* to, EnbIniSection section, ReadOnlySpan<byte> entry, ReadOnlySpan<byte> key)
    {
        var text = EnbIniClass.FindEntry(section, entry) is { } found ? found.Value : key;
        fixed (byte* p = text) to->Assign(p, (uint)text.Length);
    }

    /// <summary>FindFactionDisplayNameByKey 007E5040(key) (cdecl): an empty text for a key that is not there; the capitals count.</summary>
    public static EnbHeapString* FindName(EnbHeapString* key)
    {
        if (!s_loaded) Load();
        var names = s_map->Find(key);
        return names == null ? s_none : &names->Name00;
    }

    /// <summary>FindFactionDescriptionByKey 007E50D0(key) (cdecl): as the name; a key that is not there is reported ("it == _Factions.end()" 00BA12DC, line 0x62).</summary>
    public static EnbHeapString* FindDescription(EnbHeapString* key)
    {
        if (!s_loaded) Load();
        var names = s_map->Find(key);
        if (names != null) return &names->Description10;
        EnbRetailReport.ReportFailIfTriggered(0x00BA12DC, File, 0x62);
        return s_none;
    }

    /// <summary>007E4F00: all of them let go; read again at the next question.</summary>
    internal static void Forget()
    {
        if (!s_loaded) return;
        s_map->Clear(&Destruct);
        s_loaded = false;
    }

    private static void Destruct(Names* names)
    {
        names->Description10.Destruct();
        names->Name00.Destruct();
    }
}
