using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>A node of the intrusive list of an ini document, on the retail heap: +4 next, +8 previous (vtable 00AE7D54, which nobody asks here: what a node is its list says).</summary>
public unsafe struct EnbIniNode
{
    /// <summary>+4</summary>
    public EnbIniNode* Next;
    /// <summary>+8</summary>
    public EnbIniNode* Prev;

    /// <summary>The unlinking that 0048A120 and each destructor begin with: a node with both links set is taken out.</summary>
    public static void Unlink(EnbIniNode* node)
    {
        if (node->Next == null || node->Prev == null) return;
        node->Prev->Next = node->Next;
        node->Next->Prev = node->Prev;
        node->Prev = null;
        node->Next = null;
    }

    /// <summary>0048A120(this = after, node) (thiscall): the node taken out of where it is; then node.prev = after, node.next = after's next, that next's previous = node when there is one, after's
    /// next = node.</summary>
    public static void LinkAfter(EnbIniNode* after, EnbIniNode* node)
    {
        Unlink(node);
        node->Prev = after;
        node->Next = after->Next;
        if (after->Next != null) after->Next->Prev = node;
        after->Next = node;
    }

    /// <summary>The node, or null when it is the sentinel at the end (its next is 0).</summary>
    internal static EnbIniNode* Real(EnbIniNode* node) => node == null || node->Next == null || node->Prev == null ? null : node;
}

/// <summary>The 0x1C list object (vtables 00AE8014 / 00B14754; IniDocumentCtor 009C7C60, the section's +0x10 by
/// ConstructClientRegistrySentinelList 0040794B): +4 the head sentinel, +0x10 the tail sentinel, the tail linked after
/// the head (tail.prev = head, tail.next = head's next = 0, head.next = tail).</summary>
public unsafe struct EnbIniList
{
    /// <summary>+4 (+8 its next, +0xC its previous)</summary>
    public EnbIniNode Head;
    /// <summary>+0x10 (+0x14 its next, +0x18 its previous)</summary>
    public EnbIniNode Tail;

    /// <summary>In place: the list does not move after this.</summary>
    public static void Construct(EnbIniList* self)
    {
        *self = default;
        EnbIniNode.LinkAfter(&self->Head, &self->Tail);
    }

    /// <summary>The append the parse does inline (009C88DE / 009C8A26): the node linked after the tail's previous.</summary>
    public static void Append(EnbIniList* self, EnbIniNode* node) => EnbIniNode.LinkAfter(self->Tail.Prev, node);

    /// <summary>The first node, or null (the test of IsIniDocumentLoaded 009C7B10 and of the parse's section check, 009C892B).</summary>
    public readonly EnbIniNode* First => EnbIniNode.Real(Head.Next);
}

/// <summary>One 8-byte slot of an IndexClass table: +0 the CRC, +4 the object.</summary>
public unsafe struct EnbIniIndexSlot
{
    public int Key;
    public void* Value;
}

/// <summary>IndexClass&lt;int, T*&gt; (0x14; 009CC5F0 zeroes it): +0 the table of (CRC, pointer) slots, +4 the count, +8 the
/// size, +0xC the sorted byte, +0x10 the archive (the last slot found; -1 for none).</summary>
public unsafe struct EnbIniIndex
{
    /// <summary>+0: on the retail heap.</summary>
    public EnbIniIndexSlot* Table;
    /// <summary>+4</summary>
    public int Count;
    /// <summary>+8</summary>
    public int Size;
    /// <summary>+0xC</summary>
    public bool IsSorted;
    /// <summary>+0x10: a slot index, -1 = null.</summary>
    public int Archive;

    /// <summary>009CC5F0.</summary>
    public void Construct() => this = new EnbIniIndex { Archive = -1 };

    /// <summary>The end that 009C7A00, 009C7D30 and 009C8020 have inline: the table freed, all of it 0.</summary>
    public void Clear()
    {
        EnbRetailHeap.FreeMemory(Table);
        Construct();
    }

    /// <summary>009CCA00(key): the archive is set and holds the key.</summary>
    public readonly bool ArchiveIs(int key) => Archive >= 0 && Table[Archive].Key == key;

    /// <summary>009CCB50 / 009CCA20(key) (thiscall): an empty table gives none; unsorted -&gt; qsort 00A29387 of the count
    /// slots by the signed CRC (009CCC50 / 009CCBD0: equal 0, greater 1, less -1), the archive cleared, sorted = 1; then
    /// the binary search (half = n / 2; a key below the middle keeps the lower half, an equal one is the slot, else the
    /// search goes on above it with n - 1 - half). Returns the slot index or -1. 009C8FD0 sorts the same way and searches
    /// with 009CCC00, which is the same search.</summary>
    public int Search(int key)
    {
        if (Count == 0) return -1;
        if (!IsSorted)
        {
            EnbCrtQsort.Sort(new Span<EnbIniIndexSlot>(Table, Count), 8, static (a, b) => a.Key == b.Key ? 0 : (a.Key > b.Key ? 1 : -1));
            Archive = -1;
            IsSorted = true;
        }
        int at = 0;
        int n = Count;
        while (n > 0)
        {
            int half = n / 2;
            int k = Table[at + half].Key;
            if (key < k) { n = half; continue; }
            if (k == key) return at + half;
            at = at + half + 1;
            n = n - 1 - half;
        }
        return -1;
    }

    /// <summary>The two-step lookup each reader does (IsPresent then the fetch): with a count, the archive when it holds
    /// the key, else <see cref="Search"/> (found: the archive = that slot). Returns the archive's object or null. The
    /// fetch's fallback (the static 00C41718 / 00C41708) is not reachable once the first step found the key.</summary>
    public void* Find(int key)
    {
        if (Count == 0) return null;
        if (!ArchiveIs(key))
        {
            int slot = Search(key);
            if (slot < 0) return null;
            Archive = slot;
        }
        return Table[Archive].Value;
    }

    /// <summary>009CC970(grow) (thiscall): grow &gt;= 0 -&gt; a table of size + grow slots, the count slots copied, the old one
    /// freed, size += grow, archive cleared, true; a negative grow -&gt; false.</summary>
    public bool Grow(int grow)
    {
        if (grow < 0) return false;
        var table = (EnbIniIndexSlot*)EnbRetailHeap.AllocateMemory((uint)((Size + grow) * sizeof(EnbIniIndexSlot)));
        for (int i = 0; i < Count; i++) table[i] = Table[i];
        EnbRetailHeap.FreeMemory(Table);
        Table = table;
        Size += grow;
        Archive = -1;
        return true;
    }

    /// <summary>The add the parse does inline: count + 1 above the size -&gt; <see cref="Grow"/>(size, or 10 at size 0) (the
    /// section index does it inline, the same steps), a failed grow adds nothing; then the slot (key, value) at the count,
    /// sorted = 0, count + 1.</summary>
    public void Add(int key, void* value)
    {
        if (Count + 1 > Size && !Grow(Size == 0 ? 10 : Size)) return;
        Table[Count].Key = key;
        Table[Count].Value = value;
        IsSorted = false;
        Count++;
    }

    /// <summary>The removal 009C8020 and 009CAAF0 have inline: the first slot of the key, the later ones moved down, the freed one zeroed, the archive cleared.</summary>
    public void Remove(int key)
    {
        for (int i = 0; i < Count; i++)
        {
            if (Table[i].Key != key) continue;
            for (int j = i + 1; j < Count; j++) Table[j - 1] = Table[j];
            Table[--Count] = default;
            Archive = -1;
            return;
        }
    }
}

/// <summary>INIEntry (0x14, vtable 00B1474C): +0xC the key, +0x10 the value, each a C string of its own on the C runtime's heap. This is the handle the readers pass about.</summary>
public readonly unsafe struct EnbIniEntry
{
    internal struct Data
    {
        public EnbIniNode Node;
        public byte* Key;   // +0xC
        public byte* Value; // +0x10
    }

    internal readonly Data* At;
    internal EnbIniEntry(void* at) => At = (Data*)at;
    internal static EnbIniEntry? Of(void* at) => at == null ? null : new EnbIniEntry(at);

    /// <summary>The key without its 0, for as long as the entry is there.</summary>
    public ReadOnlySpan<byte> Key => EnbIniClass.TextAt(At->Key);
    /// <summary>The value without its 0, for as long as the entry is there.</summary>
    public ReadOnlySpan<byte> Value => EnbIniClass.TextAt(At->Value);
    /// <summary>The next one of the section, or none.</summary>
    public EnbIniEntry? Next => Of(EnbIniNode.Real(At->Node.Next));

    internal static Data* Make(ReadOnlySpan<byte> key, ReadOnlySpan<byte> value)
    {
        var self = EnbRetailHeap.AllocateMemory<Data>();
        self->Node = default;
        self->Value = EnbIniClass.StrDup(value);
        self->Key = EnbIniClass.StrDup(key);
        return self;
    }

    /// <summary>009C7850(1): both texts freed, the node taken out of its list, itself freed.</summary>
    internal static void Delete(Data* self)
    {
        EnbRuntimeHeap.Free(self->Key);
        EnbRuntimeHeap.Free(self->Value);
        EnbIniNode.Unlink(&self->Node);
        EnbRetailHeap.FreeMemory(self);
    }
}

/// <summary>INISection (0x40, vtable 00B14750 over 00B1476C): +0xC the name, +0x10 the entry list, +0x2C the entry
/// index. This is the handle the readers pass about.</summary>
public readonly unsafe struct EnbIniSection
{
    internal struct Data
    {
        public EnbIniNode Node;
        public byte* Name;             // +0xC
        public EnbIniList Entries;     // +0x10
        public EnbIniIndex EntryIndex; // +0x2C
    }

    internal readonly Data* At;
    internal EnbIniSection(void* at) => At = (Data*)at;
    internal static EnbIniSection? Of(void* at) => at == null ? null : new EnbIniSection(at);

    /// <summary>The name without its 0, for as long as the section is there.</summary>
    public ReadOnlySpan<byte> Name => EnbIniClass.TextAt(At->Name);
    /// <summary>The next one of the document, or none.</summary>
    public EnbIniSection? Next => Of(EnbIniNode.Real(At->Node.Next));
    /// <summary>The first entry, or none.</summary>
    public EnbIniEntry? FirstEntry => EnbIniEntry.Of(At->Entries.First);
    /// <summary>+0x30: how many entries the index has.</summary>
    public int EntryCount => At->EntryIndex.Count;

    internal static Data* Make(ReadOnlySpan<byte> name)
    {
        var self = EnbRetailHeap.AllocateMemory<Data>();
        self->Node = default;
        self->Name = EnbIniClass.StrDup(name);
        EnbIniList.Construct(&self->Entries);
        self->EntryIndex.Construct();
        return self;
    }

    /// <summary>vt+0(1), with 009C7A00: the name freed, every entry deleted, the table freed, the node taken out of its list, itself freed.</summary>
    internal static void Delete(Data* self)
    {
        EnbRuntimeHeap.Free(self->Name);
        while (self->Entries.First != null) EnbIniEntry.Delete((EnbIniEntry.Data*)self->Entries.First);
        self->EntryIndex.Clear();
        EnbIniNode.Unlink(&self->Node);
        EnbRetailHeap.FreeMemory(self);
    }
}

/// <summary>The retail INI document (INIClass, 0x10, vtable 00B14758), as IniDocumentCtor 009C7C60 builds it: +4 the
/// section list, +8 the section index, +0xC the name (&quot;&lt;unknown&gt;&quot; 00BC61A4). Sections and entries are found by
/// the CRC of their names only (ComputeCStringCrc32 009D4840), as retail does.
/// <para>All of it lies on the retail heap: whoever makes a document destroys it, as in retail (<see cref="Dispose"/>: a local one with "using"). This is the handle: a copy is the same document, and
/// a handle that nobody made (default) is none (<see cref="IsNull"/>). What a reader gets as a span is the document's own text.</para></summary>
public readonly unsafe struct EnbIniClass : IDisposable
{
    private struct Data
    {
        public EnbIniList* Sections;      // +4
        public EnbIniIndex* SectionIndex; // +8
        public byte* Name;                // +0xC
    }

    private readonly Data* _at;

    /// <summary>IniDocumentCtor 009C7C60.</summary>
    public EnbIniClass()
    {
        _at = EnbRetailHeap.AllocateMemory<Data>();
        _at->Sections = EnbRetailHeap.AllocateMemory<EnbIniList>();
        EnbIniList.Construct(_at->Sections);
        _at->SectionIndex = EnbRetailHeap.AllocateMemory<EnbIniIndex>();
        _at->SectionIndex->Construct();
        _at->Name = Duplicate(Unknown);
    }

    /// <summary>IniDocumentDtor 009C7FC0 (009C7D30 for one that stands alone), with 009C8020(0, 0): every section deleted, the list, the index and its table, the name and itself freed. Nothing for a
    /// handle that is none; the owner forgets the handle.</summary>
    public void Dispose()
    {
        if (_at == null) return;
        Clear();
        EnbRetailHeap.FreeMemory(_at->Sections);
        EnbRetailHeap.FreeMemory(_at->SectionIndex);
        EnbRetailHeap.FreeMemory(_at->Name);
        EnbRetailHeap.FreeMemory(_at);
    }

    /// <summary>009C8020(0, 0): every section deleted, the index emptied, the name "&lt;unknown&gt;" again.</summary>
    public void Clear()
    {
        while (_at->Sections->First != null) EnbIniSection.Delete((EnbIniSection.Data*)_at->Sections->First);
        _at->SectionIndex->Clear();
        SetName(Unknown);
    }

    /// <summary>No document was made.</summary>
    public bool IsNull => _at == null;

    /// <summary>"&lt;unknown&gt;" (00BC61A4).</summary>
    private static ReadOnlySpan<byte> Unknown => "<unknown>"u8;

    private void SetName(ReadOnlySpan<byte> name)
    {
        EnbRetailHeap.FreeMemory(_at->Name);
        _at->Name = null;
        _at->Name = Duplicate(name);
    }

    private void SetName(string name)
    {
        EnbRetailHeap.FreeMemory(_at->Name);
        _at->Name = null;
        _at->Name = (byte*)EnbRetailHeap.AllocateMemory((uint)name.Length + 1);
        int length = System.Text.Encoding.Latin1.GetBytes(name, new Span<byte>(_at->Name, name.Length));
        _at->Name[length] = 0;
    }

    // DuplicateCString 009D05B0
    private static byte* Duplicate(ReadOnlySpan<byte> text) => Copy((byte*)EnbRetailHeap.AllocateMemory((uint)StrLen(text) + 1), text);

    /// <summary>_strdup of a text up to its 0.</summary>
    internal static byte* StrDup(ReadOnlySpan<byte> text) => Copy((byte*)EnbRuntimeHeap.Malloc((uint)StrLen(text) + 1), text);

    private static byte* Copy(byte* to, ReadOnlySpan<byte> text)
    {
        int length = StrLen(text);
        text[..length].CopyTo(new Span<byte>(to, length));
        to[length] = 0;
        return to;
    }

    internal static ReadOnlySpan<byte> TextAt(byte* text) => System.Runtime.InteropServices.MemoryMarshal.CreateReadOnlySpanFromNullTerminated(text);

    /// <summary>+4: the first section, or none.</summary>
    public EnbIniSection? FirstSection => EnbIniSection.Of(_at->Sections->First);
    /// <summary>+8</summary>
    internal ref EnbIniIndex SectionIndex => ref *_at->SectionIndex;
    /// <summary>+0xC</summary>
    public ReadOnlySpan<byte> Name => TextAt(_at->Name);

    /// <summary>DAT_00C0CC04: an empty value is kept as &quot; &quot; (00B6E948) when set. Only read (refs: 009C85AA, 009C87A1),
    /// never written: 0.</summary>
    public static bool KeepEmptyValues => false;

    // MessageBoxA(0, text, "Duplicate CRC in INI file." 00BC61B0, MB_ICONHAND) in retail, which waits for the player. Here it is a line among retail's reports.
    private static void TellDuplicate(string text) => EnbRetailReport.LogErrorMessage(0x00BDA908, 0x00BC61B0, 0, 0, 0x00BC61CC, System.Text.Encoding.Latin1.GetBytes(text));

    /// <summary>IsIniDocumentLoaded 009C7B10 (fastcall): the section list holds a section.</summary>
    public bool IsLoaded => _at->Sections->First != null;

    // ---- ComputeCStringCrc32 009D4840(text, 0) ----

    // The table 00BC7828 is the reflected CRC-32 table of 0xEDB88320 (entries 1, 2 and 255 checked against client.exe:
    // 77073096, EE0E612C, 2D02EF8D); it is built here the same way.
    private static readonly uint[] s_crcTable = BuildCrcTable();
    private static uint[] BuildCrcTable()
    {
        var t = new uint[256];
        for (uint i = 0; i < 256; i++)
        {
            uint c = i;
            for (int b = 0; b < 8; b++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
            t[i] = c;
        }
        return t;
    }

    /// <summary>ComputeCStringCrc32 009D4840(text, seed) (cdecl): crc = ~seed; per byte up to the first 0: crc = (crc &gt;&gt; 8)
    /// ^ table[(byte ^ crc) &amp; 0xFF]; the result ~crc. Case is not folded.</summary>
    public static uint Crc32(ReadOnlySpan<byte> text, uint seed = 0)
    {
        uint crc = ~seed;
        foreach (byte b in text)
        {
            if (b == 0) break;
            crc = (crc >> 8) ^ s_crcTable[(b ^ crc) & 0xFF];
        }
        return ~crc;
    }

    private static int Key(ReadOnlySpan<byte> text) => unchecked((int)Crc32(text));

    // ---- C string helpers ----

    /// <summary>strlen of a C string in a buffer (the whole span when it holds no 0).</summary>
    public static int StrLen(ReadOnlySpan<byte> s)
    {
        int n = s.IndexOf((byte)0);
        return n < 0 ? s.Length : n;
    }

    /// <summary>TrimAsciiWhitespaceInPlace 009DB030 (cdecl) on a C string: p = the first byte above 0x20 (or the 0); p
    /// past the start -&gt; the rest moved down with its 0. Then from i = strlen - 1 down, while i &gt;= 0, the byte at the old
    /// p is not 0 and byte i is below 0x21: byte i = 0. (The byte at the old p is read in place after the move, so text
    /// whose leading run is at least its moved length keeps its trailing white space, as retail does.)</summary>
    public static void Trim(Span<byte> s)
    {
        int p = 0;
        if (s[0] != 0)
        {
            byte b = s[0];
            do
            {
                if (b > 0x20) break;
                b = s[p + 1];
                p++;
            } while (b != 0);
            if (p != 0)
            {
                int n = StrLen(s[p..]) + 1;
                s.Slice(p, n).CopyTo(s);
            }
        }
        for (int i = StrLen(s) - 1; i >= 0 && s[p] != 0 && s[i] < 0x21; i--)
            s[i] = 0;
    }

    // ---- Load: IniDocumentLoadFile 009C82E0 and the parse 009C8380 ----

    /// <summary>The file straw of IniDocumentLoadFile (vtable 00B1475C; 0x14: +0xC the file, +0x10 opened here). Get
    /// 009E56D0(buffer, n): no file or n &lt;= 0 -&gt; 0; the file open (vt+0x18) -&gt; Read (vt+0x24); else opened-here = 1, and
    /// Is_Available(0) (vt+0x14) with Open(1) (vt+0x1C) -&gt; Read; otherwise 0.</summary>
    private struct FileStraw
    {
        public IEnbFileClass? File;
        public bool OpenedHere;

        public int Get(Span<byte> buffer)
        {
            if (File is null || buffer.Length <= 0) return 0;
            if (File.IsOpen) return File.Read(buffer);
            OpenedHere = true;
            return File.IsAvailable(0) && File.Open(1) != 0 ? File.Read(buffer) : 0;
        }

        /// <summary>009E5730: with a file the straw opened (+0x10), Close (vt+0x38).</summary>
        public void Release()
        {
            if (File is not null && OpenedHere)
            {
                File.Close();
                OpenedHere = false;
                File = null;
            }
        }
    }

    /// <summary>The parse's cache straw (vtable 00B14770; the 0x1000-byte buffer 009DD000 at +0xC, +0x18 the index, +0x1C
    /// the bytes held), chained to the file straw. Get 009E6190(dst, n): the held bytes first (memmove, at most n); while
    /// more is wanted, the chain's Get into the whole buffer (009E57F0), index 0; none -&gt; the total so far.</summary>
    private ref struct CacheStraw
    {
        public Span<byte> Buffer;
        public int Index;
        public int Length;

        public int Get(ref FileStraw chain, scoped Span<byte> dst)
        {
            int total = 0;
            int n = dst.Length;
            if (n <= 0) return 0;
            while (true)
            {
                if (Length > 0)
                {
                    int k = n <= Length ? n : Length;
                    Buffer.Slice(Index, k).CopyTo(dst[total..]);
                    total += k;
                    n -= k;
                    Index += k;
                    Length -= k;
                }
                if (n == 0) return total;
                Length = chain.Get(Buffer);
                Index = 0;
                if (Length == 0) return total;
            }
        }
    }

    /// <summary>009E6300(straw, buffer, size, &amp;eof) (cdecl): no size -&gt; 0. Bytes one at a time: '\n' ends the line; '\r'
    /// is dropped; another byte is kept while count + 1 &lt; size. When a Get gives no byte: eof = 1. The line ends with a 0,
    /// is trimmed (009DB030), and its length is returned.</summary>
    private static int ReadLine(ref CacheStraw cache, ref FileStraw file, Span<byte> buffer, ref bool eof)
    {
        int size = buffer.Length;
        if (size == 0) return 0;
        int count = 0;
        Span<byte> one = stackalloc byte[1];
        bool newline = false;
        while (cache.Get(ref file, one) == 1)
        {
            byte c = one[0];
            if (c == 10) { newline = true; break; }
            if (c != 13 && count + 1 < size) buffer[count++] = c;
        }
        if (!newline) eof = true;
        buffer[count] = 0;
        Trim(buffer);
        return StrLen(buffer);
    }

    /// <summary>IniDocumentLoadFile 009C82E0(name) (thiscall): ResolveFile 009D0720 through the factory (PTR_00BC77DC vt+4;
    /// none gives the null file, which never has data); the file straw; the name (+0xC) = the file's name (vt+4) for the
    /// parse; 009C8380(the straw); the straw released (009E5730); the name = the argument; the file given back (vt+8).
    /// Returns the parse's result.</summary>
    public bool LoadFile(IEnbFileFactory files, string name)
    {
        var file = files.GetFile(name);
        var straw = new FileStraw { File = file };
        SetName(file is null ? "" : file.FileName());
        bool result = Parse(ref straw);
        straw.Release();
        SetName(name);
        if (file is not null) files.ReturnFile(file);
        return result;
    }

    /// <summary>009C7DA0(file) (thiscall), the load after IniDocumentCtor's fields: the name (+0xC) = the file's name (vt+4)
    /// duplicated (the "&lt;unknown&gt;" copy freed first); the file straw over it; 009C8380(the straw); the straw released
    /// (009E5730). The name stays the file's; the file is the caller's (ResolveFile / ReleaseResolvedFile around it). A null
    /// file (ResolveFile found none) parses nothing, as <see cref="LoadFile"/>.</summary>
    public void LoadFromFile(IEnbFileClass? file)
    {
        SetName(file is null ? "" : file.FileName());
        var straw = new FileStraw { File = file };
        Parse(ref straw);
        straw.Release();
    }

    /// <summary>009C8380(straw) (thiscall): a cache straw of 0x1000 bytes chained to it; lines read into a 0x1000-byte buffer (009E6300). Lines are
    /// skipped up to the first starting with '[' that holds ']' (eof first -&gt; false). A document that already has sections (+8 count &gt; 0)
    /// takes the merge path (009C8452..009C85E8): per header line the name ('[' -&gt; ' ', the first ']' cut, trimmed) is copied, eof then ends it
    /// with true; each next line until a header (eof then ends it with true) is cut / split as below and, with a key and a value, goes to <see
    /// cref="PutString"/>(name, key, value), false ending it with false; eof after a line ends it with true. Otherwise per section: '[' -&gt; ' ',
    /// the first ']' cut, trimmed; a section (0x40) named by a copy. Each next line until one starting with '[' holding ']' or eof: a ';' cuts the
    /// line (then trimmed); a line of nonzero read length not starting with ';' or '=' and holding '=' splits there, the key trimmed and nonempty,
    /// the value trimmed (empty: skipped, 00C0CC04 is 0); an entry (0x14) with copies of value and key; its key's CRC already in the section's
    /// index (the archive, else 009CCA20) -&gt; the duplicate message (&quot;%s - Duplicate Entry \&quot;%s\&quot; in section \&quot;%s\&quot;
    /// (%s)\n&quot; 00BC61CC with &quot;INIClass::Load&quot; the key, the section's name, the document's name; snprintf 0x200, OutputDebugStringA,
    /// MessageBoxA) and the entry deleted; else added to the index and appended to the entry list. At the section's end: no entry -&gt; the section
    /// deleted; else added to the section index by its name's CRC and appended to the section list. Eof ends it with true; a header line starts the
    /// next section.</summary>
    private bool Parse(ref FileStraw file)
    {
        bool hasSections = SectionIndex.Count > 0;
        Span<byte> buffer = stackalloc byte[0x1000];
        var cache = new CacheStraw { Buffer = buffer };
        // 009C8380's frame: the 0x40-byte section name copy at ESP+0x44 runs straight into the 0x1000-byte line at ESP+0x84
        // (the merge path's strcpy of a longer name spills into the line, as retail's does).
        Span<byte> frame = stackalloc byte[0x1040];
        frame.Clear();
        Span<byte> line = frame[0x40..];
        bool eof = false;
        while (true)
        {
            ReadLine(ref cache, ref file, line, ref eof);
            if (eof) return false;
            if (line[0] == (byte)'[' && StrChr(line, (byte)']') >= 0) break;
        }
        if (hasSections)
        {
            while (true)
            {
                line[0] = 0x20;
                int close = StrChr(line, (byte)']');
                if (close >= 0) line[close] = 0;
                Trim(line);
                line[..(StrLen(line) + 1)].CopyTo(frame); // strcpy to the copy at ESP+0x44
                if (eof) return true;
                while (true)
                {
                    int read = ReadLine(ref cache, ref file, line, ref eof);
                    if (line[0] == (byte)'[' && StrChr(line, (byte)']') >= 0)
                    {
                        if (eof) return true;
                        break;
                    }
                    int semi = StrChr(line, (byte)';');
                    if (semi >= 0)
                    {
                        line[semi] = 0;
                        Trim(line);
                    }
                    if (read != 0 && line[0] != (byte)';' && line[0] != (byte)'=')
                    {
                        int eq = StrChr(line, (byte)'=');
                        if (eq >= 0)
                        {
                            line[eq] = 0;
                            int value = eq + 1;
                            Trim(line);
                            if (StrLen(line) != 0)
                            {
                                Trim(line[value..]);
                                // An empty value is skipped unless 00C0CC04 is set (then the literal " " 00B6E948).
                                ReadOnlySpan<byte> valueText = line[value..];
                                if (StrLen(valueText) != 0 || KeepEmptyValues)
                                {
                                    if (StrLen(valueText) == 0) valueText = " "u8;
                                    if (!PutString(frame, line, valueText)) return false;
                                }
                            }
                        }
                    }
                    if (eof) return true;
                }
            }
        }
        while (true)
        {
            line[0] = 0x20;
            int close = StrChr(line, (byte)']');
            if (close >= 0) line[close] = 0;
            Trim(line);
            var section = EnbIniSection.Make(line);
            while (true)
            {
                int read = ReadLine(ref cache, ref file, line, ref eof);
                if (line[0] == (byte)'[' && StrChr(line, (byte)']') >= 0) break;
                int semi = StrChr(line, (byte)';');
                if (semi >= 0)
                {
                    line[semi] = 0;
                    Trim(line);
                }
                if (read != 0 && line[0] != (byte)';' && line[0] != (byte)'=')
                {
                    int eq = StrChr(line, (byte)'=');
                    if (eq >= 0)
                    {
                        line[eq] = 0;
                        int value = eq + 1;
                        Trim(line);
                        if (StrLen(line) != 0)
                        {
                            Trim(line[value..]);
                            if (StrLen(line[value..]) != 0) AddEntry(section, line, line[value..]);
                            else if (KeepEmptyValues) AddEntry(section, line, " "u8);
                        }
                    }
                }
                if (eof) break;
            }
            if (section->Entries.First == null) EnbIniSection.Delete(section);
            else
            {
                SectionIndex.Add(Key(TextAt(section->Name)), section);
                EnbIniList.Append(_at->Sections, &section->Node);
            }
            if (eof) return true;
        }
    }

    /// <summary>009CAAF0(section, key, value) (thiscall): a null section or key -&gt; false. The section by its name's CRC in the
    /// section index; none: a new section (0x40) named by a copy, appended to the section list (0048A120), added to the section
    /// index (a failed grow adds nothing). The key's CRC in its entry index: an entry there whose key differs (strcmp) -&gt; the
    /// duplicate message (&quot;INIClass::Put_String&quot; 00BC622C, the key, the section, the document's name); then the first
    /// index slot holding that entry key's CRC (a linear scan) is removed (the later slots moved down, count - 1, the freed slot
    /// zeroed, the archive cleared) and the entry deleted (vt+0(1), its list links undone). A nonempty value: a new entry (0x14)
    /// with copies of value and key, appended to the entry list, added to the entry index (009CC610). True.</summary>
    public bool PutString(ReadOnlySpan<byte> section, ReadOnlySpan<byte> key, ReadOnlySpan<byte> value)
    {
        // The C strings are passed by pointer (the merge path hands its stack copies); a null pointer is a default span.
        if (System.Runtime.CompilerServices.Unsafe.IsNullRef(ref System.Runtime.InteropServices.MemoryMarshal.GetReference(section))
            || System.Runtime.CompilerServices.Unsafe.IsNullRef(ref System.Runtime.InteropServices.MemoryMarshal.GetReference(key))) return false;
        var s = (EnbIniSection.Data*)SectionIndex.Find(Key(section));
        if (s == null)
        {
            s = EnbIniSection.Make(section);
            EnbIniList.Append(_at->Sections, &s->Node);
            SectionIndex.Add(Key(TextAt(s->Name)), s);
        }
        ref var index = ref s->EntryIndex;
        var old = (EnbIniEntry.Data*)index.Find(Key(key));
        if (old != null)
        {
            if (!TextAt(old->Key).SequenceEqual(key[..StrLen(key)]))
            {
                string text = string.Format("{0} - Duplicate Entry \"{1}\" in section \"{2}\" ({3})\n", "INIClass::Put_String",
                    System.Text.Encoding.Latin1.GetString(key[..StrLen(key)]), System.Text.Encoding.Latin1.GetString(section[..StrLen(section)]),
                    System.Text.Encoding.Latin1.GetString(Name));
                if (text.Length > 0x1FF) text = text[..0x1FF];
                System.Diagnostics.Debug.Write(text);
                TellDuplicate(text);
            }
            index.Remove(Key(TextAt(old->Key)));
            EnbIniEntry.Delete(old);
        }
        if (StrLen(value) != 0)
        {
            var entry = EnbIniEntry.Make(key, value);
            EnbIniList.Append(&s->Entries, &entry->Node);
            index.Add(Key(key), entry);
        }
        return true;
    }

    /// <summary>009C8020(section, no entry) (thiscall): the section of the name's CRC taken out of the index and the list and deleted; none: nothing.</summary>
    public void RemoveSection(ReadOnlySpan<byte> name)
    {
        var section = (EnbIniSection.Data*)SectionIndex.Find(Key(name));
        if (section == null) return;
        SectionIndex.Remove(Key(TextAt(section->Name)));
        EnbIniSection.Delete(section);
    }

    /// <summary>*PTR_00BC77E4: the factory of files that are written.</summary>
    public static IEnbFileFactory? WritingFiles;

    /// <summary>009C8BD0(name) (thiscall, RET 4): the document written to the file of the factory *PTR_00BC77E4, 009C8C70 through the pipe 00B1477C:
    /// per section "[name]", its lines "key=value" and an empty line. The bytes written; 0 without a file. The document's name is the file's
    /// meanwhile and this one after it. The pipe opens a file that is not open (vt+0x18) before it writes (009E6510: Open(2); one that does not open
    /// is tried again at the next piece) and closes at the end what it opened (009E64E0).</summary>
    public int Save(IEnbFileFactory files, string name)
    {
        int written = 0;
        if (files.GetFile(name) is { } file)
        {
            SetName(file.FileName());
            bool openedHere = false;
            void Put(ReadOnlySpan<byte> text)
            {
                if (text.Length <= 0) return;
                if (!file.IsOpen)
                {
                    openedHere = true;
                    file.Open(2);
                }
                written += file.Write(text);
            }
            for (var s = FirstSection; s is { } section; s = section.Next)
            {
                Put("["u8);
                Put(section.Name);
                Put("]"u8);
                Put("\r\n"u8);
                for (var n = section.FirstEntry; n is { } entry; n = entry.Next)
                {
                    Put(entry.Key);
                    Put("="u8);
                    Put(entry.Value);
                    Put("\r\n"u8);
                }
                Put("\r\n"u8);
            }
            if (openedHere) file.Close();
            files.ReturnFile(file);
        }
        SetName(name);
        return written;
    }

    // Retail makes the entry first and deletes it (vt+0(1) = 009C7850) when its key is there already; here it is made when it is wanted.
    private void AddEntry(EnbIniSection.Data* section, ReadOnlySpan<byte> key, ReadOnlySpan<byte> value)
    {
        key = key[..StrLen(key)];
        int crc = Key(key);
        ref var index = ref section->EntryIndex;
        if (index.Count != 0)
        {
            bool present = index.ArchiveIs(crc);
            if (!present)
            {
                int slot = index.Search(crc);
                if (slot >= 0) { index.Archive = slot; present = true; }
            }
            if (present)
            {
                string text = string.Format("{0} - Duplicate Entry \"{1}\" in section \"{2}\" ({3})\n", "INIClass::Load",
                    System.Text.Encoding.Latin1.GetString(key), System.Text.Encoding.Latin1.GetString(TextAt(section->Name)),
                    System.Text.Encoding.Latin1.GetString(Name));
                if (text.Length > 0x1FF) text = text[..0x1FF];
                System.Diagnostics.Debug.Write(text);
                TellDuplicate(text);
                return;
            }
        }
        var entry = EnbIniEntry.Make(key, value);
        index.Add(crc, entry);
        EnbIniList.Append(&section->Entries, &entry->Node);
    }

    private static int StrChr(ReadOnlySpan<byte> s, byte c)
    {
        int n = StrLen(s);
        int i = s[..n].IndexOf(c);
        return i;
    }

    // ---- lookups ----

    /// <summary>FindIniSectionByName 009C8DD0(name) (thiscall): the section of the name's CRC in the section index (the
    /// archive, else the sorted binary search), or null.</summary>
    public EnbIniSection? FindSection(ReadOnlySpan<byte> name) => EnbIniSection.Of(SectionIndex.Find(Key(name)));

    /// <summary>009C8FD0(section, entry) (thiscall): the section as <see cref="FindSection"/>, then the entry of the key's
    /// CRC in its index, or null.</summary>
    public EnbIniEntry? FindEntry(ReadOnlySpan<byte> section, ReadOnlySpan<byte> entry)
    {
        var s = (EnbIniSection.Data*)SectionIndex.Find(Key(section));
        return s == null ? null : EnbIniEntry.Of(s->EntryIndex.Find(Key(entry)));
    }

    /// <summary>009CC0D0(entry) of a section: the entry of the key's CRC in its index, or null.</summary>
    public static EnbIniEntry? FindEntry(EnbIniSection section, ReadOnlySpan<byte> entry) => EnbIniEntry.Of(section.At->EntryIndex.Find(Key(entry)));

    /// <summary>The lookup every getter does: the section CRC in the section index, then the key's CRC in its entry index
    /// (009CCB50 / 009CCA20 with the archives).</summary>
    private EnbIniEntry? Lookup(ReadOnlySpan<byte> section, ReadOnlySpan<byte> key) => FindEntry(section, key);

    /// <summary>009CA770(section, key, default) (thiscall): with a value, sscanf &quot;%f&quot; (00B71A44) into the default's slot
    /// (no number keeps it); a value holding '%' gives that times 0.01f (00AE72F8). No value: the default.</summary>
    public float GetFloat(ReadOnlySpan<byte> section, ReadOnlySpan<byte> key, float fallback)
    {
        if (Lookup(section, key) is not { } entry) return fallback;
        float value = fallback;
        if (EnbCrtFloatScan.Installed.ScanFloat(entry.Value, out uint bits) == 1) value = BitConverter.UInt32BitsToSingle(bits);
        if (entry.Value.IndexOf((byte)'%') < 0) return value;
        return value * 0.01f;
    }

    /// <summary>ConfigGetInteger 009CA1C0(section, key, default) (thiscall): with a value: a leading '$' -&gt; sscanf &quot;$%x&quot;
    /// (00BC6218) into the default's slot; else its last byte through tolower 00A2704D is 'h' -&gt; sscanf &quot;%xh&quot; (00BC6214);
    /// else atoi 00A27762. No value: the default.</summary>
    public int GetInt(ReadOnlySpan<byte> section, ReadOnlySpan<byte> key, int fallback)
    {
        if (Lookup(section, key) is not { } entry) return fallback;
        var v = entry.Value;
        if (v[0] == (byte)'$') return ScanHex(v, 1, out int x) ? x : fallback;
        byte last = v[v.Length - 1];
        if (last == (byte)'h' || last == (byte)'H') return ScanHex(v, 0, out int y) ? y : fallback;
        return EnbCrtCType.Installed.Atoi(v, 0);
    }

    /// <summary>The &quot;%x&quot; conversion of the VS2003 sscanf (_input 00A33CE0) from an index: white space skipped (isspace),
    /// a '-' (negates) or '+', a &quot;0x&quot; / &quot;0X&quot; prefix consumed (a '0' not followed by 'x' counts as a digit), then hex
    /// digits (isxdigit, the table &amp; 0x80) as value * 16 + digit (wrapping). No digit -&gt; nothing assigned.</summary>
    private static bool ScanHex(ReadOnlySpan<byte> text, int at, out int value)
    {
        var ctype = EnbCrtCType.Installed;
        int n = StrLen(text);
        static int Inc(ReadOnlySpan<byte> text, ref int at, int n) => at < n ? text[at++] : -1;
        int c;
        do c = Inc(text, ref at, n); while (c >= 0 && ctype.IsSpace(c));
        bool negative = false;
        if (c == '-') { negative = true; c = Inc(text, ref at, n); }
        else if (c == '+') c = Inc(text, ref at, n);
        bool started = false;
        if (c == '0')
        {
            c = Inc(text, ref at, n);
            if (c == 'x' || c == 'X') c = Inc(text, ref at, n);
            else started = true;
        }
        uint number = 0;
        while (c >= 0 && (ctype.Entry(c) & 0x80) != 0)
        {
            int digit = ctype.IsDigit(c) ? c - '0' : (c & 0xDF) - 'A' + 10;
            number = unchecked(number * 16 + (uint)digit);
            started = true;
            c = Inc(text, ref at, n);
        }
        value = unchecked((int)(negative ? 0u - number : number));
        return started;
    }

    /// <summary>IniGetString 009CAEA0(section, key, default, buffer, size) (thiscall): size below 2 -&gt; 0; the value (or the
    /// default without one) strncpy'd to size bytes, the last byte 0, trimmed (009DB030); returns its length.</summary>
    public int GetString(ReadOnlySpan<byte> section, ReadOnlySpan<byte> key, ReadOnlySpan<byte> fallback, Span<byte> buffer)
    {
        int size = buffer.Length;
        if (size < 2) return 0;
        ReadOnlySpan<byte> source = Lookup(section, key) is { } entry ? entry.Value : fallback[..StrLen(fallback)];
        buffer.Clear();
        source[..Math.Min(source.Length, size)].CopyTo(buffer);
        buffer[size - 1] = 0;
        Trim(buffer);
        return StrLen(buffer);
    }

    /// <summary>009CB020(out, section, key, default) (thiscall, RET 0x10): the value (or the default without one) assigned
    /// to the StringClass: n = strlen + 1, EnsureCapacity(n), the length dword n - 1 (not on the shared empty string), n
    /// bytes copied (REP MOVSD / MOVSB).</summary>
    public void GetStringClass(ref EnbStringClass result, ReadOnlySpan<byte> section, ReadOnlySpan<byte> key, ReadOnlySpan<byte> fallback)
    {
        ReadOnlySpan<byte> text = Lookup(section, key) is { } entry ? entry.Value : fallback;
        result.AssignText(text[..StrLen(text)]);
    }

    /// <summary>009CBC00(out, section, key, default) (thiscall): as <see cref="GetVector2"/> with sscanf "%d,%d,%d"
    /// (00B94490) into the stack words of its arguments: x the section's CRC, y the key's CRC (009D4840), z the default's
    /// address (a stack address in retail; 0 here); a number not converted keeps its word. No value or an empty text: the
    /// default.</summary>
    public (int X, int Y, int Z) GetInt3(ReadOnlySpan<byte> section, ReadOnlySpan<byte> key, int x0, int y0, int z0)
    {
        if (Lookup(section, key) is not { } entry) return (x0, y0, z0);
        Span<byte> text = stackalloc byte[0x40];
        text.Clear();
        var value = entry.Value;
        value[..Math.Min(value.Length, 0x40)].CopyTo(text);
        text[0x3F] = 0;
        Trim(text);
        int n = StrLen(text);
        if (n == 0) return (x0, y0, z0);
        int x = Key(section), y = Key(key), z = 0;
        ReadOnlySpan<byte> s = text[..n];
        int at = 0;
        if (ScanDecimal(s, ref at, out int a))
        {
            x = a;
            if (at < n && s[at] == (byte)',')
            {
                at++;
                if (ScanDecimal(s, ref at, out int b))
                {
                    y = b;
                    if (at < n && s[at] == (byte)',')
                    {
                        at++;
                        if (ScanDecimal(s, ref at, out int c)) z = c;
                    }
                }
            }
        }
        return (x, y, z);
    }

    /// <summary>The "%d" conversion of the VS2003 sscanf (_input 00A33CE0): white space skipped (isspace), a '-' (negates)
    /// or '+', then decimal digits (isdigit) as value * 10 + digit (wrapping); the first other byte is left for the
    /// format. No digit -&gt; nothing assigned.</summary>
    private static bool ScanDecimal(ReadOnlySpan<byte> text, ref int at, out int value)
    {
        var ctype = EnbCrtCType.Installed;
        int n = text.Length;
        while (at < n && ctype.IsSpace(text[at])) at++;
        bool negative = false;
        if (at < n && text[at] == (byte)'-') { negative = true; at++; }
        else if (at < n && text[at] == (byte)'+') at++;
        uint number = 0;
        bool started = false;
        while (at < n && ctype.IsDigit(text[at]))
        {
            number = unchecked(number * 10 + (uint)(text[at] - '0'));
            started = true;
            at++;
        }
        value = unchecked((int)(negative ? 0u - number : number));
        return started;
    }

    /// <summary>009CB860(section, key, default) (thiscall): the value's first byte through toupper 00A2850B (C locale):
    /// '0', 'F', 'N' false, '1', 'T', 'Y' true; anything else or no value: the default.</summary>
    public bool GetBool(ReadOnlySpan<byte> section, ReadOnlySpan<byte> key, bool fallback)
    {
        if (Lookup(section, key) is not { } entry) return fallback;
        int c = entry.Value[0];
        if (c is >= 'a' and <= 'z') c -= 0x20;
        return c switch
        {
            '0' or 'F' or 'N' => false,
            '1' or 'T' or 'Y' => true,
            _ => fallback,
        };
    }

    /// <summary>009CB2E0(section, key, default, names) (thiscall): with a value, the index of the first name of the
    /// 0-ended table that compares equal by stricmp 00A2A9A0 (ASCII letters folded); else the default.</summary>
    public int GetEnum(ReadOnlySpan<byte> section, ReadOnlySpan<byte> key, int fallback, byte[][] names)
    {
        if (Lookup(section, key) is not { } entry) return fallback;
        for (int i = 0; i < names.Length; i++)
            if (Stricmp(names[i], entry.Value)) return i;
        return fallback;
    }

    /// <summary>009CBF60(out, section, key, default) (thiscall): with a value, its text strncpy'd to 0x40 bytes (the last 0), trimmed
    /// (009DB030); nonempty -&gt; sscanf &quot;%f,%f&quot; (00BBB548) into the stack words that held the section's CRC (x) and the
    /// key's CRC (y) (009D4840), which are the result: a number not converted leaves its CRC bits. No value or an empty text: the
    /// default.</summary>
    public System.Numerics.Vector2 GetVector2(ReadOnlySpan<byte> section, ReadOnlySpan<byte> key, System.Numerics.Vector2 fallback)
    {
        if (Lookup(section, key) is not { } entry) return fallback;
        Span<byte> text = stackalloc byte[0x40];
        text.Clear();
        var value = entry.Value;
        value[..Math.Min(value.Length, 0x40)].CopyTo(text);
        text[0x3F] = 0;
        Trim(text);
        if (StrLen(text) == 0) return fallback;
        uint x = unchecked((uint)Key(section));
        uint y = unchecked((uint)Key(key));
        var scan = EnbCrtFloatScan.Installed;
        ReadOnlySpan<byte> bytes = text[..StrLen(text)];
        if (scan.ScanFloat(bytes, 0, out uint b0, out int at) == 1)
        {
            x = b0;
            if (at < bytes.Length && bytes[at] == (byte)',' && scan.ScanFloat(bytes, at + 1, out uint b1, out _) == 1) y = b1;
        }
        return new System.Numerics.Vector2(BitConverter.UInt32BitsToSingle(x), BitConverter.UInt32BitsToSingle(y));
    }

    /// <summary>009CBDE0(out, section, key, default) (thiscall): as <see cref="GetVector2"/> with "%f,%f,%f" (00B726A8). A third number that is not converted leaves the address of the default in retail, which as a number is
    /// next to nothing: 0 here.</summary>
    public System.Numerics.Vector3 GetVector3(ReadOnlySpan<byte> section, ReadOnlySpan<byte> key, System.Numerics.Vector3 fallback)
    {
        if (Lookup(section, key) is not { } entry) return fallback;
        Span<byte> text = stackalloc byte[0x40];
        text.Clear();
        var value = entry.Value;
        value[..Math.Min(value.Length, 0x3F)].CopyTo(text);
        Trim(text);
        int length = StrLen(text);
        if (length == 0) return fallback;
        Span<uint> bits = [unchecked((uint)Key(section)), unchecked((uint)Key(key)), 0];
        var scan = EnbCrtFloatScan.Installed;
        for (int i = 0, at = 0; i < 3; i++, at++)
        {
            if (i != 0 && (at >= length || text[at] != (byte)',')) break;
            if (scan.ScanFloat(text[..length], i == 0 ? 0 : at + 1, out uint number, out at) != 1) break;
            bits[i] = number;
            at--;
        }
        return new System.Numerics.Vector3(BitConverter.UInt32BitsToSingle(bits[0]), BitConverter.UInt32BitsToSingle(bits[1]), BitConverter.UInt32BitsToSingle(bits[2]));
    }

    /// <summary>The equality test of stricmp 00A2A9A0 / CompareStringsCaseInsensitive (ASCII letters folded) on two C
    /// strings.</summary>
    internal static bool Stricmp(ReadOnlySpan<byte> a, ReadOnlySpan<byte> b)
    {
        a = a[..StrLen(a)];
        b = b[..StrLen(b)];
        if (a.Length != b.Length) return false;
        for (int i = 0; i < a.Length; i++)
        {
            int x = a[i], y = b[i];
            if (x is >= 'A' and <= 'Z') x += 0x20;
            if (y is >= 'A' and <= 'Z') y += 0x20;
            if (x != y) return false;
        }
        return true;
    }
}
