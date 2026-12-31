using System.Runtime.CompilerServices;
using System.Text;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>What a spline of the database is (+8).</summary>
public enum EnbSplineType
{
    /// <summary>A spline of the packet before its data is read.</summary>
    None = -1,
    /// <summary>No curve of its own: three splines, name_R, name_G and name_B.</summary>
    Colour = 1,
    /// <summary>A spline that blends two others, named by +0x2C and +0x30.</summary>
    Blend = 2,
    /// <summary>A linear curve.</summary>
    Linear = 3,
    /// <summary>A Catmull-Rom spline.</summary>
    CatmullRom = 4,
}

/// <summary>An entry of the database (0x4C bytes on the heap; constructors 00489050 and, for a packet, 00489480; destructor 00489590).</summary>
public unsafe struct EnbSpline
{
    private const uint File = 0x00B71D98, FalseText = 0x00B6F5E0, NameText = 0x00B71EBC;

    /// <summary>+0: its own copy.</summary>
    public byte* Name;
    /// <summary>+4: its own copy, or null.</summary>
    public byte* Description;
    /// <summary>+8</summary>
    public EnbSplineType Type;
    /// <summary>+0xC: a colour spline uses it (00487660).</summary>
    public bool IsColourPart;
    /// <summary>+0xD: from the file; only the editor's code reads it.</summary>
    public byte ByteD;
    /// <summary>+0x10..+0x1C: from the file; only the editor's code reads them.</summary>
    public uint Word10, Word14, Word18, Word1C;
    /// <summary>+0x20</summary>
    public EnbCurve1D* Curve;
    /// <summary>+0x24, +0x28: 0; nothing reached writes them.</summary>
    public uint Word24, Word28;
    /// <summary>+0x2C / +0x30: the CRCs of the names of the two splines a <see cref="EnbSplineType.Blend"/> one uses.</summary>
    public uint BlendCrcA, BlendCrcB;
    /// <summary>+0x34..+0x3C: as +0x24.</summary>
    public uint Word34, Word38, Word3C;
    /// <summary>+0x40 / +0x44 / +0x48: the CRCs of name_R, name_G and name_B.</summary>
    public uint RedCrc, GreenCrc, BlueCrc;

    private void ClearWords()
    {
        Word24 = Word28 = BlendCrcA = BlendCrcB = Word34 = Word38 = Word3C = 0;
        RedCrc = GreenCrc = BlueCrc = 0;
    }

    /// <summary>00489050(type, name, description, colour part, null, null). Type 0 reports line 0xB23 and one above 4 line 0xB2A; both
    /// leave +0x20 as the block had it. The two names of a blend spline are null at the ported call.</summary>
    public static EnbSpline* Construct(EnbSpline* self, EnbSplineType type, byte* name, byte* description, bool colourPart)
    {
        self->ClearWords();
        if (name == null) EnbRetailReport.ReportAssertionFailure(NameText, File, 0xAEB);
        self->ByteD = 0;
        self->IsColourPart = colourPart;
        switch (type)
        {
            case (EnbSplineType)0:
                EnbRetailReport.ReportAssertionFailure(FalseText, File, 0xB23);
                break;
            case EnbSplineType.Colour:
                self->Curve = null;
                break;
            case EnbSplineType.Linear:
                self->Curve = EnbCurve1D.NewLinear();
                break;
            case EnbSplineType.Blend:
            case EnbSplineType.CatmullRom:
                self->Curve = EnbCatmullRomSpline1D.New();
                break;
            default:
                EnbRetailReport.ReportAssertionFailure(FalseText, File, 0xB2A);
                break;
        }
        self->Type = type;
        self->Name = Copy(name);
        self->Description = description == null ? null : Copy(description);
        return self;
    }

    /// <summary>00489480(at): "&lt;no name&gt;" and "&lt;no description&gt;", then the data at <paramref name="at"/> (00489830). Retail
    /// writes the description over the name (raw 0048951C: EDI from [EBP], not [EBP + 4]) and leaves the block of +4 unwritten: 17
    /// bytes into a block with room for 12, over the next block's header. The port writes the 12 that fit.</summary>
    public static EnbSpline* ConstructFromPacket(EnbSpline* self, ref byte* at, byte* end)
    {
        self->ClearWords();
        self->IsColourPart = false;
        self->ByteD = 0;
        self->Curve = null;
        ReadOnlySpan<byte> description = "<no description>\0"u8;
        self->Name = (byte*)EnbRetailHeap.AllocateMemory((uint)"<no name>\0"u8.Length);
        self->Description = (byte*)EnbRetailHeap.AllocateMemory((uint)description.Length);
        description[..12].CopyTo(new Span<byte>(self->Name, 12));
        self->Type = EnbSplineType.None;
        self->Word18 = self->Word10 = self->Word14 = self->Word1C = 0;
        self->ReadPacket(ref at, end);
        return self;
    }

    /// <summary>00489590, then FreeMemory, as every caller does.</summary>
    public static void Delete(EnbSpline* self)
    {
        EnbRetailHeap.FreeMemory(self->Name);
        EnbRetailHeap.FreeMemory(self->Description);
        EnbCurve1D.Free(self->Curve);
        EnbRetailHeap.FreeMemory(self);
    }

    /// <summary>00489830(at): a byte with the type, then its data; <paramref name="at"/> goes on behind it. A spline keeps its type:
    /// another one reports line 0xC1B, leaves the spline and the position alone. The old curve is deleted and a new one made: for a blend
    /// spline one key (value, 0.5) and the two CRCs, for a curve the loop byte, a count and (value, time) pairs. A colour spline gets its
    /// three CRCs. An unknown type reports line 0xC9A. Not as in retail, which knows no end: nothing is read behind <paramref name="end"/>,
    /// a number there is 0 and the keys end.</summary>
    public void ReadPacket(ref byte* at, byte* end)
    {
        if (at >= end) return;
        var type = (EnbSplineType)at[0];
        byte* p = at + 1;
        if (Type != EnbSplineType.None && Type != type)
        {
            EnbRetailReport.ReportAssertionFailure(FalseText, File, 0xC1B);
            return;
        }
        EnbCurve1D.Free(Curve);
        Curve = null;
        Type = type;
        switch (type)
        {
            case EnbSplineType.Colour:
                RedCrc = NextWord(ref p, end);
                GreenCrc = NextWord(ref p, end);
                BlueCrc = NextWord(ref p, end);
                break;
            case EnbSplineType.Blend:
                Curve = EnbCatmullRomSpline1D.New();
                Curve->Vt->AddKey(Curve, BitConverter.UInt32BitsToSingle(NextWord(ref p, end)), 0.5f, 0);
                BlendCrcA = NextWord(ref p, end);
                BlendCrcB = NextWord(ref p, end);
                break;
            case EnbSplineType.Linear:
            case EnbSplineType.CatmullRom:
                Curve = type == EnbSplineType.Linear ? EnbCurve1D.NewLinear() : EnbCatmullRomSpline1D.New();
                Curve->Vt->SetLooping(Curve, p < end && *p != 0);
                p++;
                for (int left = (int)NextWord(ref p, end); left != 0 && p + 8 <= end; left--)
                {
                    float value = BitConverter.UInt32BitsToSingle(NextWord(ref p, end));
                    float time = BitConverter.UInt32BitsToSingle(NextWord(ref p, end));
                    Curve->Vt->AddKey(Curve, value, time, 0);
                }
                break;
            default:
                EnbRetailReport.ReportAssertionFailure(FalseText, File, 0xC9A);
                break;
        }
        at = p;
    }

    internal static uint NextWord(ref byte* p, byte* end)
    {
        uint value = p + 4 <= end ? Unsafe.ReadUnaligned<uint>(p) : 0;
        p += 4;
        return value;
    }

    /// <summary>The strlen, AllocateMemory and copy that is inline everywhere.</summary>
    internal static byte* Copy(byte* text)
    {
        int length = Length(text) + 1;
        var copy = (byte*)EnbRetailHeap.AllocateMemory((uint)length);
        Buffer.MemoryCopy(text, copy, length, length);
        return copy;
    }

    internal static int Length(byte* text)
    {
        int n = 0;
        while (text[n] != 0) n++;
        return n;
    }
}

/// <summary>A link of the database's list: +4 the next, +8 the one before. A sentinel is a bare link (0xC bytes).</summary>
public unsafe struct EnbSplineLink
{
    /// <summary>+4</summary>
    public EnbSplineLink* Next;
    /// <summary>+8</summary>
    public EnbSplineLink* Previous;

    /// <summary>0048A0E0: out of its list when it has both links.</summary>
    public static void Unlink(EnbSplineLink* self)
    {
        if (self->Next == null || self->Previous == null) return;
        self->Previous->Next = self->Next;
        self->Next->Previous = self->Previous;
        self->Previous = null;
        self->Next = null;
    }

    /// <summary>0048A120: behind <paramref name="self"/>.</summary>
    public static void InsertBehind(EnbSplineLink* self, EnbSplineLink* node)
    {
        Unlink(node);
        node->Previous = self;
        node->Next = self->Next;
        if (self->Next != null) self->Next->Previous = node;
        self->Next = node;
    }
}

/// <summary>A node of the database (0x1C bytes on the heap, vtable 00AEA4B4 with the destructor 00489FB0 only).</summary>
public unsafe struct EnbSplineNode
{
    /// <summary>+4 / +8</summary>
    public EnbSplineLink Link;
    /// <summary>+0x10</summary>
    public EnbSpline* Spline;
    /// <summary>+0x14: the CRC of the spline's name.</summary>
    public uint Crc;
    /// <summary>+0x18: 1 the first of its bucket, 2 the last, 0x18 in the list, 0x20 deleted when it is taken out, 0x44 from the
    /// constructor.</summary>
    public uint Flags;
}

/// <summary>The splines of the client (0x850 bytes, client +0x1148, made and loaded from splines.wsd by ClientBaseCtor 00726100):
/// app\shared\spln_db.cpp. It lies on the retail heap with all it holds, because a packet (00737C10) changes and adds splines while
/// the game runs, and the orbital objects keep pointers to its curves. <para>Not ported, because nothing in client.exe calls them:
/// the whole of spline.cpp 00483820..004845F0 (curves out of ini files), and the editor's part of spln_db.cpp: save 00484D00,
/// 00485020..004853A0, 00485620..00486D80, 00487190..00487400, 00487900..004883A0, 004887F0, 00488FB0, 00489BC0; the packet's writer
/// 00486E10 / 00486EF0 / 00489660 has one caller, 008A57A0, that nothing calls.</para></summary>
public unsafe struct EnbSplineDatabase
{
    private const int BucketCount = 0x200;

    [InlineArray(BucketCount)]
    private struct BucketArray { private nint _first; }

    /// <summary>+8: the head sentinel (its next +0xC is the first node); +0x14: the tail.</summary>
    private EnbSplineLink _head, _tail;
    /// <summary>+0x20: a bucket's first node; the others of the bucket follow it in the list up to the one with flag 2.</summary>
    private BucketArray _buckets;
    /// <summary>+0x820</summary>
    public int Count;
    /// <summary>+0x824</summary>
    public int UsedBuckets;
    /// <summary>+0x828: the file's texts, from 1 on; element 0 is null.</summary>
    public EnbHeapDynamicVector<nint> Texts;
    /// <summary>+0x840: the file's name, its own copy, or null. (+0x844 is 0 and nothing reached reads it.)</summary>
    public byte* FileName;
    /// <summary>+0x848: there are splines. (+0x84C is the editor's file handle, -1; nothing reached opens it.)</summary>
    public bool HasSplines;

    // 00BE34A8: the header of the file last read (0x10 bytes); the second word is the number of splines.
    private struct Header { public uint Version, SplineCount, Word8, WordC; }
    private static Header s_header;

    /// <summary>AllocateMemory(0x850) and the constructor 004845F0(null), as ClientBaseCtor calls it.</summary>
    public static EnbSplineDatabase* New()
    {
        var self = EnbRetailHeap.AllocateMemory<EnbSplineDatabase>();
        self->_head = default;
        self->_tail = default;
        EnbSplineLink.InsertBehind(&self->_head, &self->_tail);
        self->Count = 0;
        self->UsedBuckets = 0;
        for (int i = 0; i < BucketCount; i++) self->_buckets[i] = 0;
        self->Texts.Construct();
        self->HasSplines = false;
        self->FileName = null;
        self->Texts.Add(0);
        return self;
    }

    /// <summary>The destructor 00484810 and FreeMemory: the file's name, the splines and the texts, then the vector and what is left of
    /// the list.</summary>
    public static void Delete(EnbSplineDatabase* self)
    {
        EnbRetailHeap.FreeMemory(self->FileName);
        self->DeleteSplinesAndTexts();
        self->Texts.Destruct();
        EnbSplineLink.Unlink(&self->_tail);
        EnbSplineLink.Unlink(&self->_head);
        EnbRetailHeap.FreeMemory(self);
    }

    /// <summary>The first node, null for an empty list.</summary>
    public readonly EnbSplineNode* First => _head.Next->Next != null ? (EnbSplineNode*)_head.Next : null;

    /// <summary>The node after this one, null at the tail (a link without both neighbours).</summary>
    public static EnbSplineNode* Next(EnbSplineNode* node)
    {
        var next = node->Link.Next;
        return next == null || next->Next == null || next->Previous == null ? null : (EnbSplineNode*)next;
    }

    /// <summary>0048A670: the node of the CRC, or null.</summary>
    public readonly EnbSplineNode* Find(uint crc)
    {
        var node = (EnbSplineNode*)_buckets[(int)(crc & (BucketCount - 1))];
        if (node == null) return null;
        while (node->Crc != crc)
        {
            if ((node->Flags & 2) != 0) return null;
            node = (EnbSplineNode*)node->Link.Next;
        }
        return node;
    }

    /// <summary>The spline of the CRC, or null.</summary>
    public readonly EnbSpline* FindSpline(uint crc)
    {
        var node = Find(crc);
        return node == null ? null : node->Spline;
    }

    /// <summary>The node made (inline in 0048A550 and 00486F60) and linked (0048AD60): the first of its bucket to the head of the list, any
    /// other behind the bucket's first, from which it takes flag 2.</summary>
    private void Insert(EnbSpline* spline, uint crc)
    {
        var node = EnbRetailHeap.AllocateMemory<EnbSplineNode>();
        node->Link = default;
        node->Spline = spline;
        node->Crc = crc;
        node->Flags = 0x44 | 0x20 | 0x18;
        int bucket = (int)(crc & (BucketCount - 1));
        var first = (EnbSplineNode*)_buckets[bucket];
        if (first == null)
        {
            // The database never moves, so the address of its sentinel holds.
            EnbSplineLink.InsertBehind((EnbSplineLink*)Unsafe.AsPointer(ref _head), &node->Link);
            node->Flags |= 3;
            _buckets[bucket] = (nint)node;
            UsedBuckets++;
        }
        else
        {
            EnbSplineLink.InsertBehind(&first->Link, &node->Link);
            if ((first->Flags & 2) != 0)
            {
                first->Flags &= ~2u;
                node->Flags |= 2;
            }
        }
        Count++;
    }

    /// <summary>0048A6C0: the bucket and the flags 1 and 2 handed on, then the node deleted (every node has flag 0x20).</summary>
    internal void Remove(EnbSplineNode* node)
    {
        uint flags = node->Flags;
        if ((flags & 1) != 0)
        {
            int bucket = (int)(node->Crc & (BucketCount - 1));
            if ((flags & 2) != 0)
            {
                node->Flags = flags & ~3u;
                _buckets[bucket] = 0;
                UsedBuckets--;
            }
            else
            {
                node->Flags = flags & ~1u;
                var next = Next(node);
                _buckets[bucket] = (nint)next;
                next->Flags |= 1;
            }
        }
        else if ((flags & 2) != 0)
        {
            node->Flags = flags & ~2u;
            ((EnbSplineNode*)node->Link.Previous)->Flags |= 2;
        }
        flags = node->Flags;
        node->Flags = flags & ~0x18u;
        EnbSplineLink.Unlink(&node->Link);
        if ((flags & 0x20) != 0) EnbRetailHeap.FreeMemory(node);
        Count--;
    }

    /// <summary>The loops 00484810 and 00484AB0 share: every spline deleted and its node taken out; the texts from the last to the
    /// first freed and taken out of the vector, but not element 0 nor a null one.</summary>
    private void DeleteSplinesAndTexts()
    {
        for (var node = First; node != null;)
        {
            var next = Next(node);
            if (node->Spline != null) EnbSpline.Delete(node->Spline);
            Remove(node);
            node = next;
        }
        HasSplines = false;
        for (int i = Texts.ActiveCount - 1; i > 0; i--)
        {
            var text = (void*)Texts.Vector[i];
            if (text == null) continue;
            EnbRetailHeap.FreeMemory(text);
            Texts.Delete(i);
        }
    }

    /// <summary>SplineDatabaseLoadFile 00484AB0: the name kept, the file through the factory; opened, the old splines go and the file is
    /// read (00488500) and checked (00487660). False when one of the three fails; what was read stays. The client does not look at
    /// the answer.</summary>
    public bool LoadFile(IEnbFileFactory files, ReadOnlySpan<byte> name)
    {
        EnbRetailHeap.FreeMemory(FileName);
        FileName = null;
        FileName = (byte*)EnbRetailHeap.AllocateMemory((uint)name.Length + 1);
        name.CopyTo(new Span<byte>(FileName, name.Length));
        FileName[name.Length] = 0;
        var file = files.GetFile(Encoding.Latin1.GetString(name))!;
        bool loaded = false;
        if (file.Open(1) != 0)
        {
            DeleteSplinesAndTexts();
            using var loader = new EnbChunkLoadClass(file);
            loaded = Parse(loader) && ValidateReferences();
        }
        files.ReturnFile(file);
        return loaded;
    }

    private static bool Read(EnbChunkLoadClass chunks, void* into, uint count)
        => (uint)chunks.Read(new Span<byte>(into, (int)count)) >= count;

    /// <summary>00488500: chunk 0x800 with the header (version 0x100, the number of splines), chunk 0x808 with the texts, and a chunk per
    /// spline. A spline whose name is there already gives its keys to that one (the tangents of a Catmull-Rom one are made again) and is
    /// deleted.</summary>
    private bool Parse(EnbChunkLoadClass chunks)
    {
        if (!chunks.OpenChunk() || chunks.CurChunkId() != 0x800) return false;
        Header header;
        if (!Read(chunks, &header, 0x10)) return false;
        s_header = header;
        if (!chunks.CloseChunk()) return false;
        if (s_header.Version != 0x100) return false;
        uint texts;
        if (!chunks.OpenChunk() || chunks.CurChunkId() != 0x808 || !Read(chunks, &texts, 4)) return false;
        Texts.Resize((int)texts + 1);
        for (uint i = 0; i < texts; i++)
        {
            byte* text = null;
            if (!ReadText(chunks, ref text)) return false;
            Texts.Add((nint)text);
        }
        if (!chunks.CloseChunk()) return false;
        for (uint i = 0; i < s_header.SplineCount; i++)
        {
            var spline = ReadSpline(chunks);
            if (spline == null) return false;
            uint crc = Crc(spline->Name);
            var known = FindSpline(crc);
            if (known == null)
            {
                Insert(spline, crc);
                continue;
            }
            if (known->Curve != null && spline->Curve != null)
            {
                EnbCurve1D.Assign(known->Curve, spline->Curve);
                if (known->Type == EnbSplineType.CatmullRom) known->Curve->Vt->UpdateTangents(known->Curve);
            }
            EnbSpline.Delete(spline);
        }
        if (Count > 0) HasSplines = true;
        return true;
    }

    /// <summary>00488F20: a length and so many bytes, into a new block when there is none; length 0 gives null.</summary>
    private static bool ReadText(EnbChunkLoadClass chunks, ref byte* text)
    {
        uint length;
        if (!Read(chunks, &length, 4)) return false;
        if (length == 0)
        {
            text = null;
            return true;
        }
        if (text == null) text = (byte*)EnbRetailHeap.AllocateMemory(length);
        return Read(chunks, text, length);
    }

    private struct SplineHeader
    {
        public EnbSplineType Type;
        public uint NameLength;
        public byte ByteD;
        public uint Word10, Word14, Word18, Word1C, Word20, Word24;
    }

    /// <summary>00488870: a chunk 0x810 or 0x811: 0x24 bytes, the name (at most 0x80), in 0x811 a description, then what the type has:
    /// nothing for a colour spline (the CRCs of its three names are made), the curve and two CRCs (0x811) or names (0x810) for a blend one,
    /// else the curve. Null on any failure; what was made until then is not freed.</summary>
    private static EnbSpline* ReadSpline(EnbChunkLoadClass chunks)
    {
        if (!chunks.OpenChunk()) return null;
        if (chunks.CurChunkId() != 0x810 && chunks.CurChunkId() != 0x811) return null;
        SplineHeader header;
        if (!Read(chunks, &header, 0x24)) return null;
        if (header.NameLength > 0x80) return null;
        byte* name = stackalloc byte[0x80 + 3];
        if (!Read(chunks, name, header.NameLength)) return null;
        byte* description = null;
        if (chunks.CurChunkId() == 0x811 && !ReadText(chunks, ref description)) return null;
        var spline = EnbSpline.Construct(EnbRetailHeap.AllocateMemory<EnbSpline>(), header.Type, name, description, false);
        spline->ByteD = header.ByteD;
        spline->Word10 = header.Word10;
        spline->Word14 = header.Word14;
        spline->Word18 = header.Word18;
        spline->Word1C = header.Word1C;
        EnbRetailHeap.FreeMemory(description);
        switch (spline->Type)
        {
            case EnbSplineType.Colour:
                byte* last = AppendPart(spline->Name, name);
                spline->RedCrc = Crc(name);
                *last = (byte)'G';
                spline->GreenCrc = Crc(name);
                *last = (byte)'B';
                spline->BlueCrc = Crc(name);
                break;
            case EnbSplineType.Blend:
                if (!ReadCurve(chunks, spline->Curve)) return null;
                if (chunks.CurChunkId() == 0x811)
                {
                    if (!Read(chunks, &spline->BlendCrcA, 4) || !Read(chunks, &spline->BlendCrcB, 4)) return null;
                }
                else
                {
                    byte* text = null;
                    if (!ReadText(chunks, ref text)) return null;
                    spline->BlendCrcA = Crc(text);
                    EnbRetailHeap.FreeMemory(text);
                    text = null;
                    if (!ReadText(chunks, ref text)) return null;
                    spline->BlendCrcB = Crc(text);
                    EnbRetailHeap.FreeMemory(text);
                }
                break;
            case EnbSplineType.Linear:
                if (!ReadLinear(chunks, spline->Curve)) return null;
                break;
            case EnbSplineType.CatmullRom:
                if (!ReadCurve(chunks, spline->Curve)) return null;
                break;
            default:
                return null;
        }
        return chunks.CloseChunk() ? spline : null;
    }

    // The case of type 3 in 00488870: the loop byte, the count, and value, time and number of each key.
    private static bool ReadLinear(EnbChunkLoadClass chunks, EnbCurve1D* curve)
    {
        byte looping;
        int count;
        float point, time;
        uint extra;
        if (!Read(chunks, &looping, 1)) return false;
        curve->Vt->SetLooping(curve, looping != 0);
        if (!Read(chunks, &count, 4)) return false;
        for (int i = 0; i < count; i++)
        {
            if (!Read(chunks, &point, 4) || !Read(chunks, &time, 4) || !Read(chunks, &extra, 4)) return false;
            curve->Vt->AddKey(curve, point, time, extra);
        }
        return true;
    }

    /// <summary>00488DC0: as a linear curve, with the two tangents behind each key. They are set (vt+0x38), but the curve still makes its own
    /// at its first evaluation.</summary>
    private static bool ReadCurve(EnbChunkLoadClass chunks, EnbCurve1D* curve)
    {
        byte looping;
        int count;
        float point, time, tangentIn, tangentOut;
        uint extra;
        if (!Read(chunks, &looping, 1)) return false;
        curve->Vt->SetLooping(curve, looping != 0);
        if (!Read(chunks, &count, 4)) return false;
        for (int i = 0; i < count; i++)
        {
            if (!Read(chunks, &point, 4) || !Read(chunks, &time, 4) || !Read(chunks, &extra, 4)) return false;
            curve->Vt->AddKey(curve, point, time, extra);
            if (!Read(chunks, &tangentIn, 4) || !Read(chunks, &tangentOut, 4)) return false;
            curve->Vt->SetTangents(curve, i, tangentIn, tangentOut);
        }
        return true;
    }

    /// <summary>SplineDatabaseValidateReferences 00487660: false when a colour spline misses one of its three (those found are marked) or a
    /// blend spline one of its two. All are looked at.</summary>
    private readonly bool ValidateReferences()
    {
        bool valid = true;
        byte* name = stackalloc byte[0x80 + 3];
        for (var node = First; node != null; node = Next(node))
        {
            var spline = node->Spline;
            if (spline->Type == EnbSplineType.Colour)
            {
                byte* last = AppendPart(spline->Name, name);
                valid &= MarkColourPart(name);
                *last = (byte)'G';
                valid &= MarkColourPart(name);
                *last = (byte)'B';
                valid &= MarkColourPart(name);
            }
            else if (spline->Type == EnbSplineType.Blend)
            {
                if (FindSpline(spline->BlendCrcA) == null) valid = false;
                if (FindSpline(spline->BlendCrcB) == null) valid = false;
            }
        }
        return valid;
    }

    private readonly bool MarkColourPart(byte* name)
    {
        var part = FindSpline(Crc(name));
        if (part == null) return false;
        part->IsColourPart = true;
        return true;
    }

    // name + "_R" (00B71DD8) into the buffer; the address of its last character.
    private static byte* AppendPart(byte* name, byte* into)
    {
        int length = EnbSpline.Length(name);
        Buffer.MemoryCopy(name, into, length, length);
        into[length] = (byte)'_';
        into[length + 1] = (byte)'R';
        into[length + 2] = 0;
        return into + length + 1;
    }

    // ComputeCStringCrc32 009D4840(text, 0)
    private static uint Crc(byte* text) => EnbCRC.Memory(new ReadOnlySpan<byte>(text, EnbSpline.Length(text)), 0);

    /// <summary>00485440(name, r, g, b): the curves of name_R, name_G and name_B. Each answer is written as its spline is found; the first
    /// that is not there gives false and leaves the rest as it was. The name is built in a block that is freed at the end.</summary>
    public readonly bool FindColour(byte* name, EnbCurve1D** red, EnbCurve1D** green, EnbCurve1D** blue)
    {
        var text = (byte*)EnbRetailHeap.AllocateMemory((uint)EnbSpline.Length(name) + 3);
        byte* last = AppendPart(name, text);
        bool found = false;
        var part = FindSpline(Crc(text));
        if (part != null)
        {
            *red = part->Curve;
            *last = (byte)'G';
            part = FindSpline(Crc(text));
            if (part != null)
            {
                *green = part->Curve;
                *last = (byte)'B';
                part = FindSpline(Crc(text));
                if (part != null)
                {
                    *blue = part->Curve;
                    found = true;
                }
            }
        }
        EnbRetailHeap.FreeMemory(text);
        return found;
    }

    /// <summary>00486F60(data), called by the spline packet 00737C10: a 16-bit count, then per spline its CRC and its data. A CRC of 0 is
    /// skipped (nothing follows it); a known spline reads its data over, an unknown one is made. The splines end with the
    /// <paramref name="length"/> bytes there are, where retail reads on.</summary>
    public void ApplyPacket(byte* data, int length)
    {
        if (length < 2) return;
        byte* at = data + 2, end = data + length;
        for (int left = Unsafe.ReadUnaligned<ushort>(data); left != 0 && at < end; left--)
        {
            uint crc = EnbSpline.NextWord(ref at, end);
            if (crc == 0) continue;
            var known = FindSpline(crc);
            if (known != null)
            {
                known->ReadPacket(ref at, end);
                continue;
            }
            Insert(EnbSpline.ConstructFromPacket(EnbRetailHeap.AllocateMemory<EnbSpline>(), ref at, end), crc);
            HasSplines = true;
        }
    }
}
