using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>What there are for buffs (buff_database.cpp 00B8D8D4, 0x18 bytes, 00676DB0; the client has one, at 00BE6014): the sections "BUFF-0", "BUFF-1" and on of buffdef.ini, by the name the server
/// gives a buff. Retail makes it at the start of the client (0052755C) and frees it at its end (00677410); here it is read at the first question, which the start asks.</summary>
public static unsafe class EnbBuffDatabase
{
    /// <summary>00B8D8D4: buff_database.cpp; "Buff Database".</summary>
    private const uint File = 0x00B8D8D4, Channel = 0x00B8D8C4, Tag = 0x00BDA908;

    // The value of a node (+0x14).
    private struct Entry
    {
        public EnbBuffInfo* Info;
    }

    private static EnbHeapStringMap<Entry>* s_map;
    private static bool s_loaded;
    private static readonly List<string> s_kinds = [];

    /// <summary>Not in the original client: their names in order, for the samples of Edit mode.</summary>
    internal static IReadOnlyList<string> Kinds
    {
        get
        {
            if (!s_loaded) Load();
            return s_kinds;
        }
    }

    /// <summary>How many kinds there are.</summary>
    public static int Count
    {
        get
        {
            if (!s_loaded) Load();
            return s_map->Count;
        }
    }

    /// <summary>BuffDefinitionDatabase_Constructor 00676DB0: up to the first number that has no section. No file: logged (line 0x2F). A name that was there already: logged (line 0x4E), and the
    /// first one stays.</summary>
    private static void Load()
    {
        s_loaded = true;
        if (s_map == null) s_map = EnbHeapStringMap<Entry>.NewStatic(typeof(Entry));
        using var ini = new EnbIniClass();
        if (!ini.LoadFile(EnbClientGameObject.Files!, "buffdef.ini"))
        {
            EnbRetailReport.LogErrorMessage(Channel, Tag, File, 0x2F, 0x00B8D90C, default);
            return;
        }
        Span<byte> name = stackalloc byte[0x10];
        "BUFF-"u8.CopyTo(name);
        for (int i = 0; ; i++)
        {
            System.Buffers.Text.Utf8Formatter.TryFormat(i, name[5..], out int digits);
            if (ini.FindSection(name[..(5 + digits)]) is not { } section) break;
            var type = Text(section, "BuffType"u8);
            var entry = s_map->FindOrAdd(type);
            if (entry->Info != null)
            {
                EnbRetailReport.LogInfoMessage(Channel, Tag, File, 0x4E, 0x00B8D838, default);
                continue;
            }
            // 00676D40 is its way back.
            var info = EnbRetailHeap.AllocateMemory<EnbBuffInfo>();
            info->Key00 = Copy(type);
            info->Model04 = Copy(Text(section, "BuffAsset"u8));
            info->Text08 = Copy(Text(section, "BuffToolTip"u8));
            info->LongText0C = Copy(Text(section, "BuffAltToolTip"u8));
            info->Good10 = ini.GetBool(section.Name, "IsGoodBuff"u8, false);
            entry->Info = info;
            s_kinds.Add(System.Text.Encoding.Latin1.GetString(type));
        }

        s_kinds.Sort(StringComparer.Ordinal);
    }

    private static ReadOnlySpan<byte> Text(EnbIniSection section, ReadOnlySpan<byte> entry)
        => EnbIniClass.FindEntry(section, entry) is { } found ? found.Value : default;

    // DuplicateCString
    private static byte* Copy(ReadOnlySpan<byte> text)
    {
        byte* copy = (byte*)EnbRetailHeap.AllocateMemory((uint)text.Length + 1);
        text.CopyTo(new Span<byte>(copy, text.Length));
        copy[text.Length] = 0;
        return copy;
    }

    /// <summary>00677660(name) (RET 4): null for one that is not there; the capitals count.</summary>
    public static EnbBuffInfo* Find(byte* name)
    {
        if (!s_loaded) Load();
        var entry = s_map->Find(EnbGadget.TextOf(name));
        return entry == null ? null : entry->Info;
    }

    /// <summary>00677410 with 00676D40: all of them let go; read again at the next question.</summary>
    internal static void Forget()
    {
        if (!s_loaded) return;
        s_map->Clear(&Free);
        s_loaded = false;
    }

    private static void Free(Entry* entry)
    {
        var info = entry->Info;
        if (info == null) return;
        EnbRetailHeap.FreeMemory(info->Key00);
        EnbRetailHeap.FreeMemory(info->Model04);
        EnbRetailHeap.FreeMemory(info->Text08);
        EnbRetailHeap.FreeMemory(info->LongText0C);
        EnbRetailHeap.FreeMemory(info);
    }
}
