using System.Text;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>A 0x14-byte entry of the interface layout map (AllocateMemory(0x14) in LoadInterfaceLayoutIni 006C52B0):
/// +0 a std::string (the lower-cased layout file name), +0x10 its use count.</summary>
public sealed class EnbInterfaceLayoutEntry
{
    /// <summary>+0: the std::string (+4 its text, +8 its length, +0xC its capacity).</summary>
    public string Name = "";
    /// <summary>+0x10: the use count.</summary>
    public int UseCount;
}

/// <summary>The interface layout map DAT_00BE67BC (0x18 bytes, AllocateMemory(0x18) and the constructor 006C4C80 (thunk
/// 004051FF) in RunClient 00526DE0; destructor 006C4F50 (thunk 004060AF) and FreeMemory at RunClient's end): an SGI hash
/// map of std::string keys (+8..+0x10 the buckets, +0x14 the count; the prime table 00AFEA50..00AFEABC, the same values
/// as 00B02E88; a key hashes by 006C8200: a copy of the key, HashSharedStringTimesFive 004115EF, modulo the bucket count)
/// from the lower-cased name of a layout ini file to its entry. LoadInterfaceLayoutIni 006C52B0 and its release 006C55B0
/// count the uses of each file; the first use loads the file's text styles into the style manager DAT_00BE67B8
/// (006C1500), the last use unloads them (006C1AA0). The window code calls both through the thunks 00401726 / 00412EA9
/// (the callers are ported with the windows).</summary>
public sealed class EnbInterfaceLayoutMap
{
    /// <summary>DAT_00BE67BC.</summary>
    public static EnbInterfaceLayoutMap? Instance;

    /// <summary>"fc_default.ini" (00B926C0).</summary>
    public static ReadOnlySpan<byte> DefaultFile => "fc_default.ini\0"u8;

    /// <summary>+0..+0x14: the map (built with 100 buckets asked: 0xC1).</summary>
    public readonly EnbLegoHashMap<EnbInterfaceLayoutEntry> Files = new(100);

    /// <summary>006C4C80 (fastcall): the map's bytes +0..+2 and +4 set from an unset stack byte (the allocator objects,
    /// no state), the buckets sized to the first prime not below 100 (the bucket vector filled with nulls, 006C8380),
    /// the count 0; then LoadInterfaceLayoutIni(this, "fc_default.ini"). The ini files come through
    /// IniDocumentLoadFile's file factory (<paramref name="files"/>).</summary>
    public EnbInterfaceLayoutMap(IEnbFileFactory files) => Load(files, DefaultFile);

    /// <summary>006C4A80(out, name) (cdecl): a std::string of the name, each byte through tolower 00A2704D (C locale:
    /// only 'A'..'Z' change; the SharedStringReserve calls only make the text unshared), assigned into the out
    /// string.</summary>
    public static string LowerKey(ReadOnlySpan<byte> name)
    {
        int n = EnbStringClass.StrLen(name);
        var chars = new char[n];
        for (int i = 0; i < n; i++)
        {
            byte b = name[i];
            chars[i] = (char)(b is >= (byte)'A' and <= (byte)'Z' ? b + 0x20 : b);
        }
        return new string(chars);
    }

    /// <summary>LoadInterfaceLayoutIni 006C52B0(name) (thiscall, RET 4): a null (an empty span here) or empty name
    /// returns. The key = 006C4A80(name); the map's find (006C62A0). No node, or a node without an entry -&gt; a new
    /// entry (AllocateMemory(0x14): the std::string = "" (00BDA908), +0x10 = 0), its string assigned the whole key
    /// (SharedStringAssignSubstring), +0x10 = 1; a copy of the entry's string inserted (006C8DF0) and the node's value
    /// set to the entry; then 006C1500(the entry's text) on the style manager DAT_00BE67B8. Else the entry's +0x10 counted
    /// up. The key released.</summary>
    public void Load(IEnbFileFactory files, ReadOnlySpan<byte> name)
    {
        if (name.IsEmpty || name[0] == 0) return;
        string key = LowerKey(name);
        var entry = Files.Find(key);
        if (entry is null)
        {
            entry = new EnbInterfaceLayoutEntry { Name = "", UseCount = 0 };
            entry.Name = key;
            entry.UseCount = 1;
            Files.Set(entry.Name, entry);
            EnbTextStyleManager.Instance!.LoadStyles(files, entry.Name);
        }
        else
        {
            entry.UseCount++;
        }
    }

    /// <summary>006C55B0(name) (thiscall, RET 4): a null name (an empty span here) returns (an empty one does not). The
    /// key = 006C4A80(name); the map's find (006C6ED0); no node -&gt; return. Else the entry's +0x10 counted down; at 0
    /// the entry's string released (+4 / +8 / +0xC = 0) and the entry freed, the key erased from the map (006C8F20),
    /// and 006C1AA0(the key's text) on the style manager DAT_00BE67B8. The key released.</summary>
    public void Release(IEnbFileFactory files, ReadOnlySpan<byte> name)
    {
        if (name.IsEmpty) return;
        string key = LowerKey(name);
        // A node always holds an entry here: LoadInterfaceLayoutIni stores one into every node it makes.
        if (Files.Find(key) is not { } entry) return;
        entry.UseCount--;
        if (entry.UseCount != 0) return;
        entry.Name = "";
        Files.EraseKey(key);
        EnbTextStyleManager.Instance!.UnloadStyles(files, key);
    }

    /// <summary>006C4F50 (fastcall): 006C55B0(this, "fc_default.ini"); then each node in the map's order (begin 006C6E60:
    /// the buckets in order, each chain from its head; the next bucket found from the node's own key, 006C8200):
    /// 006C1AA0(the entry's text) on DAT_00BE67B8 and the entry's string released and the entry freed (the node stays);
    /// then the map cleared twice (each node's key released (006CA040) and the node freed, the buckets emptied, the count
    /// 0: the clear inline, then the hashtable's own destructor) and the bucket vector freed.</summary>
    public void Destroy(IEnbFileFactory files)
    {
        Release(files, DefaultFile);
        foreach (var node in Files.Entries())
        {
            var entry = node.Value;
            EnbTextStyleManager.Instance!.UnloadStyles(files, entry.Name);
            entry.Name = "";
        }
        Files.Clear(null);
        Files.Clear(null);
    }

    /// <summary>The key's bytes as the window code passes them (a C string).</summary>
    public static byte[] CString(string text) => Encoding.Latin1.GetBytes(text + "\0");
}
