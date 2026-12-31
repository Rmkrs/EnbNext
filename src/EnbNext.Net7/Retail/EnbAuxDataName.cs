using System.Runtime.CompilerServices;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Retail;

/// <summary>The interned texts (app\shared\auxdata\permstr.cpp): one copy of every text for the life of the program, so equal texts have the
/// same address and names compare by it. The table 00BE3B30 has the first prime from 1500 on as its bucket count (00BE3B34); a bucket is a
/// chain of 0xC-byte nodes, newest first. <para>Retail counts its users in 00BE3B38: every static that interns a text adds one (004ADC50,
/// 004AE1E0) and takes it back at process exit (004AE2D0 frees the table). Here the class makes the table once and it stays. Retail interns
/// before main on one thread; a class of the port can be initialised on any, so the table has a lock, which retail does not
/// have.</para></summary>
public static unsafe class EnbInternedText
{
    private struct Node
    {
        /// <summary>+0</summary>
        public byte* Text;
        /// <summary>+4</summary>
        public uint Hash;
        /// <summary>+8</summary>
        public Node* Next;
    }

    private static readonly Lock s_lock = new();
    private static readonly int s_bucketCount = FirstPrimeFrom(0x5DC);
    private static readonly Node** s_table = MakeTable();

    /// <summary>00BE3B34.</summary>
    public static int BucketCount => s_bucketCount;

    /// <summary>00BDA908: the empty text, interned.</summary>
    public static readonly byte* Empty = Intern(""u8);

    private static int FirstPrimeFrom(int number)
    {
        for (; number > 2; number++)
        {
            int divisor = 2;
            while (number % divisor != 0)
                if (++divisor >= number) return number;
        }
        return number;
    }

    private static Node** MakeTable()
    {
        var table = (Node**)EnbRetailHeap.AllocateMemory((uint)(s_bucketCount * sizeof(Node*)));
        for (int i = 0; i < s_bucketCount; i++) table[i] = null;
        return table;
    }

    // Inline in 004ADE20: each character is added as a signed one.
    internal static uint Hash(byte* text, out uint length)
    {
        uint hash = 0;
        for (length = 0; text[length] != 0; length++)
        {
            hash = (hash + (uint)(sbyte)text[length]) * 0x401;
            hash ^= hash >> 6;
        }
        return hash;
    }

    /// <summary>InternCString 004ADE20: the one copy of the text.</summary>
    public static byte* Intern(byte* text)
    {
        uint hash = Hash(text, out uint length);
        lock (s_lock)
        {
            Node** bucket = s_table + hash % (uint)s_bucketCount;
            for (var node = *bucket; node != null; node = node->Next)
                if (node->Hash == hash && Equal(node->Text, text)) return node->Text;
            var made = EnbRetailHeap.AllocateMemory<Node>();
            made->Hash = hash;
            made->Next = *bucket;
            made->Text = (byte*)EnbRetailHeap.AllocateMemory(length + 1);
            Unsafe.CopyBlockUnaligned(made->Text, text, length + 1);
            *bucket = made;
            return made->Text;
        }
    }

    /// <summary>For the static names of a class: a literal, without its 0 in the span.</summary>
    public static byte* Intern(ReadOnlySpan<byte> text)
    {
        byte* copy = stackalloc byte[text.Length + 1];
        text.CopyTo(new Span<byte>(copy, text.Length));
        copy[text.Length] = 0;
        return Intern(copy);
    }

    private static bool Equal(byte* a, byte* b)
    {
        while (*a == *b)
        {
            if (*a == 0) return true;
            a++;
            b++;
        }
        return false;
    }
}

/// <summary>A name of an AuxData property (0x34 bytes; app\shared\auxdata\name.cpp): parts with a '.' between them. Every text in it is
/// interned, so it is copied freely. (004AD380..004ADC50). Not ported, because nothing calls them: 004AD4B0, 004AD500, 004AD610,
/// 004AD7D0, 004ADB80.</summary>
public unsafe struct EnbAuxDataName
{
    private const uint File = 0x00B73598, SamePlaceText = 0x00B73588, PartCountText = 0x00B73568, NoPartText = 0x00B73560, JoinText = 0x00B735CC;

    /// <summary>How many parts a name can have.</summary>
    public const int MaxParts = 10;

    [InlineArray(MaxParts)]
    private struct PartArray { private nint _first; }

    /// <summary>+0: the whole name.</summary>
    public byte* Text;
    /// <summary>+4..+0x28</summary>
    private PartArray _parts;
    /// <summary>+0x2C: how many parts, -1 while the name has not been split.</summary>
    public int Count;
    /// <summary>+0x30: there is a '*' in it.</summary>
    public bool HasWildcard;

    // 00BE3B24, made at the first match: the part that is every part.
    private static readonly byte* s_any = EnbInternedText.Intern("*"u8);

    /// <summary>A part, interned.</summary>
    public readonly byte* Part(int index) => (byte*)_parts[index];

    /// <summary>ConstructAuxDataName 004AD380.</summary>
    public void Construct(byte* text)
    {
        Text = EnbInternedText.Intern(text);
        _parts = default;
        Count = -1;
        HasWildcard = Find(text, (byte)'*') != null;
    }

    /// <summary>004AD3F0 (copy constructor); the assignment 004AD460 leaves the parts behind the count as they were, which nothing
    /// reads.</summary>
    public void ConstructCopy(EnbAuxDataName* other) => this = *other;

    private static byte* Find(byte* text, byte character)
    {
        for (; *text != 0; text++)
            if (*text == character) return text;
        return null;
    }

    private static int Copy(byte* text, byte* into)
    {
        int n = 0;
        while ((into[n] = text[n]) != 0) n++;
        return n;
    }

    /// <summary>The two places in 004AD890 that store a part. Retail reports an eleventh and stores it behind the ten, over the count;
    /// here it is reported and not stored. The names of the trees have at most six parts.</summary>
    private void AddPart(byte* part, int line)
    {
        if (Count + 1 > MaxParts)
        {
            EnbRetailReport.ReportAssertionFailure(PartCountText, File, line);
            return;
        }
        _parts[Count++] = (nint)EnbInternedText.Intern(part);
    }

    /// <summary>004AD890: the parts out of the text. An empty part is reported (0x8A), as is the eleventh (0x8C, 0x99) and a name without
    /// any (0x9E).</summary>
    public void Split()
    {
        byte* buffer = stackalloc byte[0x100];
        Copy(Text, buffer);
        Count = 0;
        byte* at = buffer, part = buffer;
        if (*at != 0)
        {
            do
            {
                if (*at != (byte)'.') continue;
                if (part == at) EnbRetailReport.ReportAssertionFailure(SamePlaceText, File, 0x8A);
                *at = 0;
                AddPart(part, 0x8C);
                part = at + 1;
            }
            while (*++at != 0);
            if (part != at) AddPart(part, 0x99);
        }
        if (Count == 0) EnbRetailReport.ReportAssertionFailure(NoPartText, File, 0x9E);
    }

    /// <summary>004AD9F0: a '.' and the other name behind this one. When both are split their parts are joined too, else this one is to be
    /// split again. Retail adds the other's count once per part (raw 004ADAE1..004ADB02), so the parts are only right for a name
    /// of one part; ported. It has two callers, 004A5000 and 004A51A0: both join a property's own name to the full name of its
    /// parent, and an own name is never split (004AD890 is called from 004AD6F0 only, that from 004AE8D0 with the full names of a
    /// finished tree and a policy's name). So two split names never meet in client.exe. Parts that would go past the ten, which
    /// retail writes over what follows, are left out after its report (0xB1).</summary>
    public void Join(EnbAuxDataName* other)
    {
        byte* buffer = stackalloc byte[0x100];
        int length = Copy(Text, buffer);
        buffer[length++] = (byte)'.';
        Copy(other->Text, buffer + length);
        Text = EnbInternedText.Intern(buffer);
        HasWildcard = HasWildcard || other->HasWildcard;
        if (Count == -1 || other->Count == -1)
        {
            Count = -1;
            return;
        }
        if (other->Count + Count > MaxParts) EnbRetailReport.ReportAssertionFailure(JoinText, File, 0xB1);
        for (int i = 0; i < other->Count; i++)
        {
            if (i + Count >= MaxParts) return;
            _parts[i + Count] = other->_parts[i];
            Count += other->Count;
        }
    }

    /// <summary>004AD6F0: the other name begins with the parts of this one, where a part "*" on either side is any part. Both are split
    /// first.</summary>
    public bool Matches(EnbAuxDataName* other)
    {
        if (Count == -1) Split();
        if (other->Count == -1) other->Split();
        if (other->Count < Count) return false;
        for (int i = 0; i < Count; i++)
        {
            nint mine = _parts[i], its = other->_parts[i];
            if (mine != its && mine != (nint)s_any && its != (nint)s_any) return false;
        }
        return true;
    }

    /// <summary>004ADBB0: the text behind the first '.', interned; the empty text for a name of one part.</summary>
    public readonly byte* WithoutFirstPart()
    {
        byte* dot = Find(Text, (byte)'.');
        return dot == null ? EnbInternedText.Empty : EnbInternedText.Intern(dot + 1);
    }
}
