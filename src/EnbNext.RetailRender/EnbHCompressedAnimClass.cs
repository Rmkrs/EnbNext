using System.Buffers.Binary;
using System.Runtime.InteropServices;
using EnbNext.RetailMath;

namespace EnbNext.RetailRender;

/// <summary>HCompressedAnimClass (0x58, 009C3B40; vtable 00B144E8, hashable 00B144E0): +0x14 the name "tree.anim"
/// (char[32]), +0x34 the tree name (char[16]), +0x44 the frame count, +0x48 the pivot count, +0x4C the flavor (0 time
/// coded, 1 adaptive delta), +0x50 the frame rate, +0x54 one 0x18-byte channel set per pivot.</summary>
public sealed unsafe class EnbHCompressedAnimClass : EnbHAnimClass
{
    /// <summary>+0x14.</summary>
    public string Name = "";
    /// <summary>+0x34.</summary>
    public string HierarchyName = "";
    /// <summary>+0x44.</summary>
    public int NumFrames;
    /// <summary>+0x48.</summary>
    public int NumPivots;
    /// <summary>+0x4C.</summary>
    public int Flavor;
    /// <summary>+0x50.</summary>
    public float FrameRate;
    /// <summary>+0x54 (null until a load finds its tree), on retail's heap.</summary>
    public EnbCompressedNodeMotionStruct* PivotChannels { get; private set; }
    // The dword before the array.
    private int _setCount;

    /// <summary>The pivot's set. A pivot that is not there is refused; retail reads behind the array.</summary>
    private ref EnbCompressedNodeMotionStruct Set(int pivot)
    {
        if ((uint)pivot >= (uint)_setCount) throw new ArgumentOutOfRangeException(nameof(pivot));
        return ref PivotChannels[pivot];
    }

    /// <summary>+0x54: a zeroed set for each of so many pivots; those there were are freed.</summary>
    public void MakeSets(int count)
    {
        FreeSets();
        PivotChannels = (EnbCompressedNodeMotionStruct*)EnbRetailHeap.AllocateMemory(checked((uint)count * (uint)sizeof(EnbCompressedNodeMotionStruct)));
        new Span<EnbCompressedNodeMotionStruct>(PivotChannels, count).Clear();
        _setCount = count;
    }

    // From the last to the first, then the array.
    private void FreeSets()
    {
        for (int i = _setCount - 1; i >= 0; i--) PivotChannels[i].Free();
        EnbRetailHeap.FreeMemory(PivotChannels);
        PivotChannels = null;
        _setCount = 0;
    }

    /// <summary>vt+4 009C3C00: each set of +0x54 (0x18 each) destroyed from the last (009C3A60: its channels freed by their kind), the array
    /// freed.</summary>
    protected override void Destruct() => FreeSets();

    /// <summary>vt+0x08 009C3BA0: +0x14.</summary>
    public override string GetName() => Name;

    /// <summary>vt+0x10 009C3BC0: +0x44.</summary>
    public override int GetNumFrames() => NumFrames;
    /// <summary>vt+0x14 009C3BD0: +0x50.</summary>
    public override float GetFrameRate() => FrameRate;
    /// <summary>vt+0x34 009C3BF0: +0x48.</summary>
    public override int GetNumPivots() => NumPivots;
    /// <summary>vt+0x38 009C4720(pivot): any of the pivot's channels +4..+0x14 (+0x54 + pivot * 0x18) set.</summary>
    public override bool IsNodeMotionPresent(int pivot)
    {
        ref var c = ref Set(pivot);
        return c.X != null || c.Y != null || c.Z != null || c.Q != null || c.Visibility != null;
    }

    /// <summary>Get_Translation 009C4350 (vt+0x1C): out = 0; flavor 0 evaluates the X, Y, Z channels present by 009C69F0,
    /// flavor 1 by 009C7540, each into its own component; another flavor leaves 0.</summary>
    public override System.Numerics.Vector3 GetTranslation(int pivot, float frame)
    {
        ref var set = ref Set(pivot);
        Span<float> v = stackalloc float[3];
        if (Flavor is 0 or 1)
        {
            if (set.X != null) set.X->EvaluateVector(frame, v);
            if (set.Y != null) set.Y->EvaluateVector(frame, v[1..]);
            if (set.Z != null) set.Z->EvaluateVector(frame, v[2..]);
        }
        return new(v[0], v[1], v[2]);
    }

    /// <summary>Get_Orientation 009C4400 (vt+0x24): flavor 0 or 1 with a Q channel (+0x10): 009C6B10 / 009C75A0; without
    /// one (0, 0, 0, 1). For another flavor retail leaves its output unwritten; Load refuses such a file, and here it is no turn.</summary>
    public override System.Numerics.Quaternion GetOrientation(int pivot, float frame)
    {
        var q = Set(pivot).Q;
        return Flavor is 0 or 1 && q != null ? q->EvaluateQuaternion(frame) : System.Numerics.Quaternion.Identity;
    }

    /// <summary>Get_Transform 009C4490 (vt+0x2C): flavor 0 or 1: the identity without a Q channel, else the matrix of its
    /// quaternion (009C6B10 / 009C75A0, then 008D2C10); the X, Y, Z channels present then evaluated straight into the
    /// translation (009C69F0 / 009C7540). Another flavor: as in GetOrientation, the identity.</summary>
    public override EnbMatrix3D GetTransform(int pivot, float frame)
    {
        if (Flavor is not (0 or 1)) return EnbMatrix3D.Identity;
        ref var set = ref Set(pivot);
        var m = set.Q != null ? EnbMatrix3D.FromQuaternion(set.Q->EvaluateQuaternion(frame)) : EnbMatrix3D.Identity;
        Span<float> v = [0f];
        if (set.X != null) { v[0] = m.M14; set.X->EvaluateVector(frame, v); m.M14 = v[0]; }
        if (set.Y != null) { v[0] = m.M24; set.Y->EvaluateVector(frame, v); m.M24 = v[0]; }
        if (set.Z != null) { v[0] = m.M34; set.Z->EvaluateVector(frame, v); m.M34 = v[0]; }
        return m;
    }

    /// <summary>Get_Visibility 009C46E0 (vt+0x30): no visibility channel (+0x14) gives true; else 009C6F50 at the frame
    /// truncated (__ftol).</summary>
    public override bool GetVisibility(int pivot, float frame)
    {
        var bits = Set(pivot).Visibility;
        return bits == null || bits->IsSet((int)frame);
    }

    /// <summary>009C3DC0(loader): the channel sets freed (009C3D50); the first chunk must be 0x281 holding a 0x2C-byte
    /// header (version, the name at +0x04, the tree name at +0x14, the frame count +0x24, the rate as a 16-bit word at
    /// +0x28, the flavor as a 16-bit word at +0x2A); +0x14 = tree name + "." (00B6E6D8) + name, +0x34 = the tree name;
    /// the tree from Get_HTree (none -> 1) gives the pivot count; the frame count, the flavor and the rate (as float) set;
    /// a zeroed channel set per pivot, each holding the flavor. Then each sub-chunk: 0x282 a motion channel of the flavor
    /// (0: time coded 0x20, 009C68B0 / 009C6910; 1: adaptive delta 0x20, 009C6FC0 / 009C70C0; another flavor: retail
    /// skips the chunk and plays what was never written; here the file's animation is refused) placed by its type (0, 1, 2 -> X, Y, Z; 6 -> Q; another type not placed) when its pivot is in range,
    /// else freed; 0x283 a time-coded bit channel (0x18, 009C6E10 / 009C6E70) as the visibility slot when in range and of
    /// type 0, else (out of range) freed. A channel that fails to load frees the sets and returns 1. No pivot shift by
    /// version here. 0 at the end. Not in retail: a channel that no set takes, or whose place is taken again, is freed; retail loses it.</summary>
    public override int Load(EnbChunkLoadClass loader)
    {
        FreeSets();
        if (!loader.OpenChunk() || loader.CurChunkId() != 0x281) return 1;
        Span<byte> header = stackalloc byte[0x2C];
        if (loader.Read(header) != 0x2C) return 1;
        loader.CloseChunk();
        string name = EnbHTreeClass.CString(header.Slice(4, 16));
        string tree = EnbHTreeClass.CString(header.Slice(0x14, 16));
        Name = tree + "." + name;
        HierarchyName = tree;
        var hierarchy = EnbW3DAssetManager.Instance?.GetHTree(HierarchyName);
        if (hierarchy is null) return 1;
        NumPivots = hierarchy.PivotCount;
        NumFrames = BinaryPrimitives.ReadInt32LittleEndian(header[0x24..]);
        Flavor = BinaryPrimitives.ReadUInt16LittleEndian(header[0x2A..]);
        if (Flavor is not (0 or 1)) EnbChunkLoadClass.Refuse($"a compressed animation of flavor {Flavor}");
        FrameRate = BinaryPrimitives.ReadUInt16LittleEndian(header[0x28..]);
        MakeSets(NumPivots);
        for (int i = 0; i < NumPivots; i++) PivotChannels[i].Flavor = Flavor;
        while (loader.OpenChunk())
        {
            uint id = loader.CurChunkId();
            if (id == 0x282)
            {
                var channel = EnbCompressedMotionChannel.Load(Flavor, loader);
                if (channel == null) { FreeSets(); return 1; }
                // The pivot is a word of the file: never below 0. A turn has four numbers, every other channel one, and a frame is looked for in the data
                // by the counts alone.
                if (channel->Type is 0 or 1 or 2 or 6 && (channel->VectorLength != (channel->Type == 6 ? 4 : 1) || !channel->HasAll()))
                {
                    string what = $"a channel of type {channel->Type} with {channel->VectorLength} numbers, too little data or times that go back";
                    EnbCompressedMotionChannel.Free(channel);
                    EnbChunkLoadClass.Refuse(what);
                }
                if (channel->Pivot < NumPivots && channel->Type is 0 or 1 or 2 or 6)
                {
                    // The slots lie behind each other: X, Y, Z, Q.
                    var slot = &(&PivotChannels[channel->Pivot])->X + Math.Min(channel->Type, 3);
                    EnbCompressedMotionChannel.Free(*slot);
                    *slot = channel;
                }
                else EnbCompressedMotionChannel.Free(channel);
            }
            else if (id == 0x283)
            {
                var channel = EnbTimeCodedBitChannelClass.Load(loader);
                if (channel == null) { FreeSets(); return 1; }
                if (channel->Pivot < NumPivots && channel->Type == 0)
                {
                    ref var set = ref Set(channel->Pivot);
                    EnbTimeCodedBitChannelClass.Free(set.Visibility);
                    set.Visibility = channel;
                }
                else EnbTimeCodedBitChannelClass.Free(channel);
            }
            loader.CloseChunk();
        }
        return 0;
    }
}

/// <summary>One pivot's channels in HCompressedAnimClass +0x54 (0x18 bytes, freed by 009C3A60): +0x00 the flavor, +0x04 X,
/// +0x08 Y, +0x0C Z, +0x10 Q, +0x14 the visibility channel.</summary>
public unsafe struct EnbCompressedNodeMotionStruct
{
    public int Flavor;
    public EnbCompressedMotionChannel* X, Y, Z, Q;
    /// <summary>+0x14.</summary>
    public EnbTimeCodedBitChannelClass* Visibility;

    /// <summary>009C3A60.</summary>
    public void Free()
    {
        EnbCompressedMotionChannel.Free(X);
        EnbCompressedMotionChannel.Free(Y);
        EnbCompressedMotionChannel.Free(Z);
        EnbCompressedMotionChannel.Free(Q);
        EnbTimeCodedBitChannelClass.Free(Visibility);
        this = default;
    }
}

/// <summary>A compressed motion channel of either flavor on retail's heap, 0x20 bytes in retail. Both begin with +0x00 the pivot, +0x04 the type
/// and +0x08 the vector length; which of the two it is retail knows from the set that holds it, here it says so itself.</summary>
[StructLayout(LayoutKind.Explicit)]
public unsafe struct EnbCompressedMotionChannel
{
    [FieldOffset(0)] public int Pivot;
    [FieldOffset(4)] public int Type;
    [FieldOffset(8)] public int VectorLength;
    [FieldOffset(0)] public EnbTimeCodedMotionChannelClass TimeCoded;
    [FieldOffset(0)] public EnbAdaptiveDeltaMotionChannelClass Adaptive;
    /// <summary>1: adaptive delta, else time coded.</summary>
    [FieldOffset(0x30)] public int Flavor;

    /// <summary>A new channel with what its load (009C6910 or 009C70C0) reads, none (and nothing left of it) when that gives false.</summary>
    public static EnbCompressedMotionChannel* Load(int flavor, EnbChunkLoadClass loader)
    {
        var made = EnbRetailHeap.AllocateMemory<EnbCompressedMotionChannel>();
        *made = new EnbCompressedMotionChannel { Flavor = flavor };
        if (flavor == 1 ? made->Adaptive.Load(loader) : made->TimeCoded.Load(loader)) return made;
        Free(made);
        return null;
    }

    /// <summary>009C68D0 or 009C7040 (what it holds) and FreeMemory; nothing for none.</summary>
    public static void Free(EnbCompressedMotionChannel* channel)
    {
        if (channel == null) return;
        if (channel->Flavor == 1)
        {
            EnbRetailHeap.FreeMemory(channel->Adaptive.Cache);
            EnbRetailHeap.FreeMemory(channel->Adaptive.Data);
        }
        else EnbRetailHeap.FreeMemory(channel->TimeCoded.Data);
        EnbRetailHeap.FreeMemory(channel);
    }

    /// <summary>Whether the data reach for the frames or packets the header names. Not in retail.</summary>
    public readonly bool HasAll() => Flavor == 1 ? Adaptive.HasAll() : TimeCoded.HasAll();

    /// <summary>The vector evaluation 009C69F0 (time coded) or 009C7540 (adaptive delta).</summary>
    public void EvaluateVector(float frame, Span<float> output)
    {
        if (Flavor == 1) Adaptive.EvaluateVector(frame, output);
        else TimeCoded.EvaluateVector(frame, output);
    }

    /// <summary>The quaternion evaluation 009C6B10 (time coded) or 009C75A0 (adaptive delta).</summary>
    public System.Numerics.Quaternion EvaluateQuaternion(float frame) => Flavor == 1 ? Adaptive.EvaluateQuaternion(frame) : TimeCoded.EvaluateQuaternion(frame);

    // The data words a load keeps: the first from the header, then the rest of the chunk. Retail's block is the rest rounded down to whole words and
    // one more, and a rest that is not whole words is read past its end; here it has room for them.
    internal static uint* ReadWords(EnbChunkLoadClass loader, uint first, int rest, out int count)
    {
        count = 0;
        if (!loader.CanHold(rest)) return null; // not in retail
        var words = (uint*)EnbRetailHeap.AllocateMemory(((uint)rest + 3 & ~3u) + 4);
        words[0] = first;
        if (loader.Read(new Span<byte>(words + 1, rest)) != rest)
        {
            EnbRetailHeap.FreeMemory(words);
            return null;
        }
        count = rest / 4 + 1;
        return words;
    }
}

/// <summary>TimeCodedMotionChannelClass (0x20, 009C68B0): +0x00 the pivot, +0x04 the type, +0x08 the vector length, +0x0C
/// the packet size (length + 1), +0x10 the time-code count, +0x14 the last packet's offset ((count - 1) * packet size),
/// +0x18 0, +0x1C the data words.</summary>
public unsafe struct EnbTimeCodedMotionChannelClass
{
    public int Pivot, Type, VectorLength, PacketSize, NumTimeCodes, LastPacket, Field18;
    /// <summary>+0x1C.</summary>
    public uint* Data;
    /// <summary>How many words that is. Not in retail.</summary>
    public int DataLength;

    /// <summary>009C6910(loader): a 0xC-byte header (the time-code count, the pivot word, the vector length byte, the type
    /// byte, the first data word); the rest of the chunk read after it (a short read frees it and gives false).</summary>
    public bool Load(EnbChunkLoadClass loader)
    {
        int rest = (int)loader.CurChunkLength() - 0xC;
        Span<byte> header = stackalloc byte[0xC];
        if (loader.Read(header) != 0xC) return false;
        Type = header[7];
        VectorLength = header[6];
        NumTimeCodes = BinaryPrimitives.ReadInt32LittleEndian(header);
        PacketSize = VectorLength + 1;
        LastPacket = unchecked((NumTimeCodes - 1) * PacketSize);
        Pivot = BinaryPrimitives.ReadUInt16LittleEndian(header[4..]);
        Field18 = 0;
        Data = EnbCompressedMotionChannel.ReadWords(loader, BinaryPrimitives.ReadUInt32LittleEndian(header[8..]), rest, out DataLength);
        return Data != null;
    }

    /// <summary>Every packet is there, and the time codes go up from 0: the search 009C6CE0 halves its way between them and ends only then.</summary>
    public readonly bool HasAll()
    {
        if (NumTimeCodes < 1 || (long)NumTimeCodes * PacketSize > DataLength || Code(0) != 0) return false;
        for (int at = PacketSize; at <= LastPacket; at += PacketSize) if (Code(at) < Code(at - PacketSize)) return false;
        return true;
    }

    private readonly uint Code(int index) => Data[index] & 0x7FFFFFFFu;

    /// <summary>009C6CE0(frame): at or past the last packet's time code, the last packet (+0x14); else a binary search
    /// over packets lo = 0, hi = count - 2: mid = ((hi - lo) &gt;&gt; 1) + lo; below mid's time code hi = mid; below the next
    /// packet's it is mid; else lo = mid, or lo + 1 when mid is lo. The packet's word index.</summary>
    public readonly int Search(uint frame)
    {
        int lo = 0, hi = NumTimeCodes - 2;
        if (frame >= Code(LastPacket)) return LastPacket;
        while (true)
        {
            int mid = ((hi - lo) >> 1) + lo;
            int at = PacketSize * mid;
            if (frame < Code(at)) { hi = mid; continue; }
            if (frame < Code(PacketSize + at)) return at;
            if (mid == lo) lo++; else lo = mid;
        }
    }

    /// <summary>009C6D60(frame): from the cached packet (+0x18): at or past its time code, the cached packet when it is the
    /// last or the frame is before the next packet; else the next packet is cached and taken when it is the last or the
    /// frame is before the one after. Otherwise 009C6CE0, cached.</summary>
    public int Find(uint frame)
    {
        int cached = Field18;
        if (Code(cached) <= frame)
        {
            if (cached == LastPacket) return cached;
            int next = PacketSize + cached;
            if (frame < Code(next)) return cached;
            Field18 = next;
            if (next == LastPacket) return next;
            if (frame < Code(next + PacketSize)) return next;
        }
        Field18 = Search(frame);
        return Field18;
    }

    // The blend fraction of 009C69F0 / 009C6B10: (frame - t0) / (t1 - t0), the codes loaded exactly (FILD qword), each
    // FSUB / FDIV rounded once to float.
    private static float Fraction(float frame, uint t0, uint t1)
        => EnbX87.AddToFloat(frame, -(double)t0) / (float)((double)t1 - t0);

    /// <summary>009C69F0(frame, out): the packet k = 009C6D60(frame truncated); the last packet ((count - 1) * packet
    /// size) or a next packet whose time code has the top bit set gives k's values (words k + 1 ..); else out[i] =
    /// (b - a) * r + a with r the fraction of the frame between the two time codes.</summary>
    public void EvaluateVector(float frame, Span<float> output)
    {
        int k = Find((uint)(int)frame);
        var data = Data;
        if (k == (NumTimeCodes - 1) * PacketSize)
        {
            for (int i = 0; i < VectorLength; i++) output[i] = BitConverter.UInt32BitsToSingle(data[k + 1 + i]);
            return;
        }
        int n = PacketSize + k;
        uint next = data[n];
        if ((next & 0x80000000u) != 0)
        {
            for (int i = 0; i < VectorLength; i++) output[i] = BitConverter.UInt32BitsToSingle(data[k + 1 + i]);
            return;
        }
        float r = Fraction(frame, data[k] & 0x7FFFFFFFu, next & 0x7FFFFFFFu);
        for (int i = 0; i < VectorLength; i++)
        {
            float a = BitConverter.UInt32BitsToSingle(data[k + 1 + i]);
            float b = BitConverter.UInt32BitsToSingle(data[n + 1 + i]);
            output[i] = (b - a) * r + a;
        }
    }

    private readonly System.Numerics.Quaternion Key(int k)
    {
        var data = Data;
        return new(BitConverter.UInt32BitsToSingle(data[k + 1]), BitConverter.UInt32BitsToSingle(data[k + 2]),
            BitConverter.UInt32BitsToSingle(data[k + 3]), BitConverter.UInt32BitsToSingle(data[k + 4]));
    }

    /// <summary>009C6B10(out, frame): as 009C69F0 with four words, the blend the slerp 008D2030 by the fraction.</summary>
    public System.Numerics.Quaternion EvaluateQuaternion(float frame)
    {
        int k = Find((uint)(int)frame);
        if (k == (NumTimeCodes - 1) * PacketSize) return Key(k);
        int n = PacketSize + k;
        uint next = Data[n];
        if ((next & 0x80000000u) != 0) return Key(k);
        float r = Fraction(frame, Data[k] & 0x7FFFFFFFu, next & 0x7FFFFFFFu);
        return EnbQuaternionSlerp.Slerp(Key(k), Key(n), r);
    }
}

/// <summary>AdaptiveDeltaMotionChannelClass (0x20, 009C6FC0): +0x00 the pivot, +0x04 the type, +0x08 the vector length,
/// +0x0C the frame count, +0x10 the scale, +0x14 the data words, +0x18 0x7FFFFFFF after a load, +0x1C a cache of
/// length * 8 bytes. The first one made fills the filter table 00BC5DE4 (240 floats, 00C0CC00 set).</summary>
public unsafe struct EnbAdaptiveDeltaMotionChannelClass
{
    public int Pivot, Type, VectorLength;

    /// <summary>00BC5DE4..00BC61A4, filled once by the first constructor (009C6FC0 asm 009C6FF0..009C702C): FILD i, FMUL
    /// float 1/240 (00B14740), FMUL double 90.0 (00B14738), FMUL double pi/180 (00AFBDD0), each rounded to 24 bits, FSTP
    /// float, FSIN, FSTP float, then 1.0f - that. FSIN is not affected by precision control: Math.Sin stands for it.</summary>
    public static readonly float[] FilterTable = BuildFilterTable();

    public int NumFrames;
    /// <summary>+0x10.</summary>
    public float Scale;
    /// <summary>+0x14.</summary>
    public uint* Data;
    /// <summary>How many words that is. Not in retail.</summary>
    public int DataLength;
    /// <summary>+0x18.</summary>
    public int LastFrame;
    /// <summary>+0x1C: the values of the cached frame (+0x18) and of the frame after it, length floats each.</summary>
    public float* Cache;

    /// <summary>00BC5DA4..00BC5DE3: the sixteen fixed scales before the filter table (1e-8 .. 1e7 as stored).</summary>
    public static readonly float[] FixedScales =
    [
        BitConverter.UInt32BitsToSingle(0x322BCC77u), BitConverter.UInt32BitsToSingle(0x33D6BF95u),
        BitConverter.UInt32BitsToSingle(0x358637BDu), BitConverter.UInt32BitsToSingle(0x3727C5ACu),
        BitConverter.UInt32BitsToSingle(0x38D1B717u), BitConverter.UInt32BitsToSingle(0x3A83126Fu),
        BitConverter.UInt32BitsToSingle(0x3C23D70Au), BitConverter.UInt32BitsToSingle(0x3DCCCCCDu),
        1f, 10f, 100f, 1000f, 10000f, 100000f, 1000000f, 10000000f,
    ];

    // 00BC5DA4[index]: the sixteen fixed scales, then the filter table.
    private static float ScaleTable(int index) => index < 16 ? FixedScales[index] : FilterTable[index - 16];

    // The packet bytes of 009C71B0 / 009C72B0: after the length initial floats, one 9-byte packet per (16-frame block,
    // component): byte 0 the scale index, then sixteen signed nibbles (low nibble first).
    private readonly ReadOnlySpan<byte> Bytes => new(Data, DataLength * 4);

    // The first values, then 9 bytes a value for each 16 frames after the first one (009C71B0).
    public readonly bool HasAll() => NumFrames > 0 && VectorLength * 4L + ((NumFrames - 1L + 15) / 16) * VectorLength * 9 <= DataLength * 4L;

    // One packet's delta for the transition out of frame (in its block's nibble frame &amp; 15).
    private static float Step(ReadOnlySpan<byte> packet, int nibble, float scale)
    {
        byte b = packet[(nibble >> 1) + 1];
        int value = ((nibble & 1) == 0 ? b : b >> 4) & 0xF;
        if ((value & 8) != 0) value |= unchecked((int)0xFFFFFFF0);
        return value * scale;
    }

    /// <summary>009C71B0(frame, out): per component c from its initial float (word c), the deltas of frames 1 .. frame
    /// added in order: packet (block * length + c) at byte length * 4 + 9 * that, each nibble value * (00BC5DA4[byte 0] *
    /// +0x10) added, each step a float.</summary>
    public readonly void DecodeFromStart(uint frame, Span<float> output)
    {
        var bytes = Bytes;
        int length = VectorLength;
        for (int c = 0; c < length; c++)
        {
            float value = BitConverter.ToSingle(bytes.Slice(c * 4, 4));
            uint at = 1;
            int packet = length * 4 + c * 9;
            while (frame >= at)
            {
                var p = bytes.Slice(packet);
                float scale = ScaleTable(p[0]) * Scale;
                bool done = false;
                for (int nibble = 0; nibble < 16; nibble++)
                {
                    value += Step(p, nibble, scale);
                    if (at == frame) { done = true; break; }
                    at++;
                }
                if (done) break;
                packet += length * 9;
            }
            output[c] = value;
        }
    }

    /// <summary>009C72B0(from, values, to, out): per component c from values[c], the deltas of the transitions from .. to - 1
    /// added in order starting in packet ((from &gt;&gt; 4) * length + c) at nibble from &amp; 15; out[c] the result.</summary>
    public readonly void DecodeStep(uint from, ReadOnlySpan<float> values, uint to, Span<float> output)
    {
        var bytes = Bytes;
        int length = VectorLength;
        for (int c = 0; c < length; c++)
        {
            float value = values[c];
            uint at = from + 1;
            int packet = length * 4 + (int)((from >> 4) * (uint)length + (uint)c) * 9;
            int nibble = (int)(from & 0xF);
            bool done = false;
            while (at <= to)
            {
                var p = bytes.Slice(packet);
                float scale = ScaleTable(p[0]) * Scale;
                for (; nibble < 16; nibble++)
                {
                    value += Step(p, nibble, scale);
                    if (at == to) { done = true; break; }
                    at++;
                }
                nibble = 0;
                if (done) break;
                packet += length * 9;
            }
            output[c] = value;
        }
    }

    /// <summary>009C73E0(frame, component): the frame clamped to count - 1 (+0xC, unsigned); the cached frame (+0x18) or the
    /// one after it answer from the cache (+0x1C); a frame before the cached one decodes from the start (009C71B0) into
    /// the cache and steps to the next frame (009C72B0) unless it is the last; two past the cached frame shifts the cache
    /// down one frame and steps to it; further on, the cache's second frame values are stepped from the cached frame (as
    /// retail passes them) to the frame, then the next. The cached frame becomes the frame.</summary>
    public float Decode(uint frame, int component)
    {
        int length = VectorLength;
        var cache = new Span<float>(Cache, length * 2);
        uint last = (uint)NumFrames - 1;
        if ((uint)NumFrames <= frame) frame = last;
        uint cached = (uint)LastFrame;
        if (cached == frame) return cache[component];
        if (cached + 1 == frame) return cache[length + component];
        if (frame < cached)
        {
            DecodeFromStart(frame, cache);
            if (frame != last) DecodeStep(frame, cache, frame + 1, cache[length..]);
            LastFrame = (int)frame;
            return cache[component];
        }
        if (frame == cached + 2)
        {
            cache[length..].CopyTo(cache);
            LastFrame = (int)(cached + 1);
            DecodeStep(cached + 1, cache, frame, cache[length..]);
            return cache[length + component];
        }
        DecodeStep(cached, cache[length..], frame, cache);
        LastFrame = (int)frame;
        if (frame != last) DecodeStep(frame, cache, frame + 1, cache[length..]);
        return cache[component];
    }

    /// <summary>009C7540(frame, out): n = the frame truncated; a = 009C73E0(n, 0), b = 009C73E0(n + 1, 0) in that order;
    /// out[0] = (frame - n) * (b - a) + a.</summary>
    public void EvaluateVector(float frame, Span<float> output)
    {
        uint n = (uint)(int)frame;
        float a = Decode(n, 0);
        float b = Decode(n + 1, 0);
        output[0] = EnbX87.AddToFloat(frame, -(double)n) * (b - a) + a;
    }

    /// <summary>009C75A0(out, frame): n = the frame truncated; components 3, 2, 1, 0 of n, then of n + 1 (009C73E0), and the
    /// slerp 008D2030 by frame - n.</summary>
    public System.Numerics.Quaternion EvaluateQuaternion(float frame)
    {
        uint n = (uint)(int)frame;
        float w0 = Decode(n, 3), z0 = Decode(n, 2), y0 = Decode(n, 1), x0 = Decode(n, 0);
        float w1 = Decode(n + 1, 3), z1 = Decode(n + 1, 2), y1 = Decode(n + 1, 1), x1 = Decode(n + 1, 0);
        return EnbQuaternionSlerp.Slerp(new(x0, y0, z0, w0), new(x1, y1, z1, w1), EnbX87.AddToFloat(frame, -(double)n));
    }

    private static float[] BuildFilterTable()
    {
        var table = new float[240];
        for (int i = 0; i < table.Length; i++)
        {
            float a = i * BitConverter.UInt32BitsToSingle(0x3B888889u);
            float b = EnbX87.MulToFloat(a, 90.0);
            float c = EnbX87.MulToFloat(b, BitConverter.UInt64BitsToDouble(0x3F91DF46AAAAAAABul));
            float s = (float)Math.Sin(c);
            table[i] = 1f - s;
        }
        return table;
    }

    /// <summary>009C70C0(loader): a 0x10-byte header (the frame count, the pivot word, the vector length byte, the type
    /// byte, the scale, the first data word); +0x18 = 0x7FFFFFFF, a length * 8 byte cache, the rest of the chunk read
    /// after the first word (a short read frees both and gives false).</summary>
    public bool Load(EnbChunkLoadClass loader)
    {
        int rest = (int)loader.CurChunkLength() - 0x10;
        Span<byte> header = stackalloc byte[0x10];
        if (loader.Read(header) != 0x10) return false;
        VectorLength = header[6];
        Type = header[7];
        Pivot = BinaryPrimitives.ReadUInt16LittleEndian(header[4..]);
        NumFrames = BinaryPrimitives.ReadInt32LittleEndian(header);
        Scale = BinaryPrimitives.ReadSingleLittleEndian(header[8..]);
        LastFrame = 0x7FFFFFFF;
        Cache = (float*)EnbRetailHeap.AllocateMemory((uint)VectorLength << 3);
        new Span<float>(Cache, VectorLength << 1).Clear(); // not in retail; no frame is the cached one yet
        Data = EnbCompressedMotionChannel.ReadWords(loader, BinaryPrimitives.ReadUInt32LittleEndian(header[0xC..]), rest, out DataLength);
        return Data != null;
    }
}

/// <summary>TimeCodedBitChannelClass (0x18, 009C6E10): +0x00 the pivot, +0x04 the type, +0x08 the default value, +0x0C
/// the time-code count, +0x10 0, +0x14 the time codes. It and its time codes are on retail's heap.</summary>
public unsafe struct EnbTimeCodedBitChannelClass
{
    public int Pivot, Type, DefaultValue, NumTimeCodes, Field10;
    /// <summary>+0x14.</summary>
    public uint* Bits;

    /// <summary>009C6E30 (its time codes) and FreeMemory; nothing for none.</summary>
    public static void Free(EnbTimeCodedBitChannelClass* channel)
    {
        if (channel == null) return;
        EnbRetailHeap.FreeMemory(channel->Bits);
        EnbRetailHeap.FreeMemory(channel);
    }

    /// <summary>A new channel (009C6E10) with what 009C6E70 reads, none (and nothing left of it) when that gives false.</summary>
    public static EnbTimeCodedBitChannelClass* Load(EnbChunkLoadClass loader)
    {
        var made = EnbRetailHeap.AllocateMemory<EnbTimeCodedBitChannelClass>();
        *made = default;
        if (made->Read(loader)) return made;
        Free(made);
        return null;
    }

    /// <summary>009C6E70(loader): a 0xC-byte header (the count, the pivot word, the type byte, the default byte, the first
    /// word); count words, the first from the header and count - 1 read (a short read frees them and gives false).</summary>
    private bool Read(EnbChunkLoadClass loader)
    {
        Span<byte> header = stackalloc byte[0xC];
        if (loader.Read(header) != 0xC) return false;
        Type = header[6];
        Pivot = BinaryPrimitives.ReadUInt16LittleEndian(header[4..]);
        NumTimeCodes = BinaryPrimitives.ReadInt32LittleEndian(header);
        DefaultValue = header[7];
        Field10 = 0;
        if (NumTimeCodes < 1 || !loader.CanHold(NumTimeCodes - 1, 4)) return false; // not in retail
        Bits = (uint*)EnbRetailHeap.AllocateMemory((uint)NumTimeCodes * 4);
        Bits[0] = BinaryPrimitives.ReadUInt32LittleEndian(header[8..]);
        int rest = NumTimeCodes * 4 - 4;
        return rest == 0 || loader.Read(new Span<byte>(Bits + 1, rest)) == rest;
    }

    /// <summary>009C6F50(frame): from 0, or from the cached index (+0x10) + 1 when the frame is at or past its time code,
    /// forward while the frame is not below the time code (signed); one back (at least 0) is cached; its top bit.</summary>
    public bool IsSet(int frame)
    {
        var bits = Bits;
        int i = 0;
        if ((int)(bits[Field10] & 0x7FFFFFFFu) <= frame) i = Field10 + 1;
        while (i < NumTimeCodes && !(frame < (int)(bits[i] & 0x7FFFFFFFu))) i++;
        i--;
        if (i < 0) i = 0;
        Field10 = i;
        return (bits[i] & 0x80000000u) != 0;
    }
}
