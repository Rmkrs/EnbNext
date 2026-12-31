using System.Buffers.Binary;
using EnbNext.RetailMath;

namespace EnbNext.RetailRender;

/// <summary>HRawAnimClass (0x54, 009C2C50; vtable 00B14480, hashable 00B14478): +0x14 the name "tree.anim" (char[32]),
/// +0x34 the tree name (char[16]), +0x44 the frame count, +0x48 the pivot count, +0x4C the frame rate, +0x50 one
/// 0x20-byte channel set per pivot.</summary>
public sealed unsafe class EnbHRawAnimClass : EnbHAnimClass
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
    public float FrameRate;
    /// <summary>+0x50 (null until a load finds its tree), on retail's heap.</summary>
    public EnbNodeMotionStruct* PivotChannels { get; private set; }
    // The dword before the array.
    private int _setCount;

    /// <summary>The pivot's set. A pivot that is not there is refused; retail reads behind the array.</summary>
    private ref EnbNodeMotionStruct Set(int pivot)
    {
        if ((uint)pivot >= (uint)_setCount) throw new ArgumentOutOfRangeException(nameof(pivot));
        return ref PivotChannels[pivot];
    }

    /// <summary>+0x50: a zeroed set for each of so many pivots; those there were are freed.</summary>
    public void MakeSets(int count)
    {
        FreeSets();
        PivotChannels = (EnbNodeMotionStruct*)EnbRetailHeap.AllocateMemory(checked((uint)count * (uint)sizeof(EnbNodeMotionStruct)));
        new Span<EnbNodeMotionStruct>(PivotChannels, count).Clear();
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

    /// <summary>vt+4 009C2D10: each set of +0x50 (0x20 each) destroyed from the last (009C2B90: its eight channels freed), the array freed.</summary>
    protected override void Destruct() => FreeSets();

    /// <summary>vt+0x08 009C2CB0: +0x14.</summary>
    public override string GetName() => Name;

    /// <summary>vt+0x10 009C2CD0: +0x44.</summary>
    public override int GetNumFrames() => NumFrames;
    /// <summary>vt+0x14 009C2CE0: +0x4C.</summary>
    public override float GetFrameRate() => FrameRate;
    /// <summary>vt+0x34 009C2D00: +0x48.</summary>
    public override int GetNumPivots() => NumPivots;
    /// <summary>vt+0x38 009C3920(pivot): any of the pivot's eight channel pointers (+0x50 + pivot * 0x20) set.</summary>
    public override bool IsNodeMotionPresent(int pivot)
    {
        ref var c = ref Set(pivot);
        return c.X != null || c.Y != null || c.Z != null || c.XR != null || c.YR != null || c.ZR != null || c.Q != null || c.Visibility != null;
    }

    /// <summary>00B144DC: 0x3EFFFFDE (just under 0.5), taken from the frame before FISTP rounds it to the nearest.</summary>
    public static readonly float RoundBias = BitConverter.UInt32BitsToSingle(0x3EFFFFDEu);

    // The frame split of 009C3320 / 009C3480 / 009C35B0: i = FISTP(float(frame - 00B144DC)) (round to nearest, even on
    // a tie), f = float(frame - i), the next frame i + 1, or 0 at or past the frame count (+0x44).
    private (int Frame, float Fraction, int Next) Split(float frame)
    {
        float biased = frame - RoundBias;
        int i = (int)MathF.Round(biased, MidpointRounding.ToEven);
        float fraction = frame - i;
        int next = i + 1;
        if (NumFrames <= next) next = 0;
        return (i, fraction, next);
    }

    // The X, Y and Z channels of a pivot at one frame (each 0 when the channel is missing).
    private static System.Numerics.Vector3 Translation(in EnbNodeMotionStruct set, int frame)
    {
        Span<float> x = [0f], y = [0f], z = [0f];
        if (set.X != null) set.X->Evaluate(frame, x);
        if (set.Y != null) set.Y->Evaluate(frame, y);
        if (set.Z != null) set.Z->Evaluate(frame, z);
        return new(x[0], y[0], z[0]);
    }

    // The Q channel at one frame: (0, 0, 0, 1) when missing.
    private static System.Numerics.Quaternion Orientation(in EnbNodeMotionStruct set, int frame)
    {
        if (set.Q == null) return System.Numerics.Quaternion.Identity;
        Span<float> value = stackalloc float[4];
        set.Q->Evaluate(frame, value);
        return new(value[0], value[1], value[2], value[3]);
    }

    // (b - a) * f + a, each step a float.
    private static float Lerp(float a, float b, float f) => (b - a) * f + a;

    /// <summary>Get_Translation 009C3320 (vt+0x1C): no X, Y or Z channel gives 0; else the frame split, the channels at i
    /// (009C7720, 0 when missing); a fraction equal to 0.0f gives those; else the channels at the next frame and per
    /// axis (b - a) * f + a.</summary>
    public override System.Numerics.Vector3 GetTranslation(int pivot, float frame)
    {
        ref var set = ref Set(pivot);
        if (set.X == null && set.Y == null && set.Z == null) return default;
        var (i, f, next) = Split(frame);
        var a = Translation(set, i);
        if (f == 0f) return a;
        var b = Translation(set, next);
        return new(Lerp(a.X, b.X, f), Lerp(a.Y, b.Y, f), Lerp(a.Z, b.Z, f));
    }

    /// <summary>Get_Orientation 009C3480 (vt+0x24): the frame split; the Q channel (+0x18) at i ((0, 0, 0, 1) when
    /// missing); a fraction of 0.0f gives it; else the same at the next frame and the slerp 008D2030 by the fraction.</summary>
    public override System.Numerics.Quaternion GetOrientation(int pivot, float frame)
    {
        ref var set = ref Set(pivot);
        var (i, f, next) = Split(frame);
        var a = Orientation(set, i);
        if (f == 0f) return a;
        return EnbQuaternionSlerp.Slerp(a, Orientation(set, next), f);
    }

    /// <summary>Get_Transform 009C35B0 (vt+0x2C): the frame split; the Q channel at i; a fraction of 0.0f: its matrix
    /// (008D2C10) with the X, Y, Z channels at i written into the translation (left 0 when missing); else the slerp of
    /// frames i and next (008D2030) as the matrix and the translation per axis (b - a) * f + a.</summary>
    public override EnbMatrix3D GetTransform(int pivot, float frame)
    {
        ref var set = ref Set(pivot);
        var (i, f, next) = Split(frame);
        var a = Orientation(set, i);
        if (f == 0f)
        {
            var m = EnbMatrix3D.FromQuaternion(a);
            Span<float> value = [0f];
            if (set.X != null) { value[0] = m.M14; set.X->Evaluate(i, value); m.M14 = value[0]; }
            if (set.Y != null) { value[0] = m.M24; set.Y->Evaluate(i, value); m.M24 = value[0]; }
            if (set.Z != null) { value[0] = m.M34; set.Z->Evaluate(i, value); m.M34 = value[0]; }
            return m;
        }
        var blended = EnbMatrix3D.FromQuaternion(EnbQuaternionSlerp.Slerp(a, Orientation(set, next), f));
        var ta = Translation(set, i);
        var tb = Translation(set, next);
        blended.M14 = Lerp(ta.X, tb.X, f);
        blended.M24 = Lerp(ta.Y, tb.Y, f);
        blended.M34 = Lerp(ta.Z, tb.Z, f);
        return blended;
    }

    /// <summary>Get_Visibility 009C38A0 (vt+0x30): no visibility channel (+0x1C) gives true; else the frame truncated
    /// (__ftol 00A264EC); inside [first, last] the bit (frame - first) of the bits (byte >> 3, bit &amp; 7) is set; outside,
    /// the default value is 1.</summary>
    public override bool GetVisibility(int pivot, float frame)
    {
        var bits = Set(pivot).Visibility;
        if (bits == null) return true;
        int n = (int)frame;
        if (bits->FirstFrame <= n && n <= bits->LastFrame)
        {
            int at = n - bits->FirstFrame;
            return (bits->Bits[at >> 3] & (1 << (at & 7))) != 0;
        }
        return bits->DefaultValue == 1;
    }

    /// <summary>009C2EF0(loader): the channel sets freed; the first chunk must be 0x201 holding a 0x2C-byte header (version,
    /// the name at +0x04, the tree name at +0x14, the frame count +0x24, the frame rate +0x28 as an integer); a version
    /// below 0x30000 shifts every pivot by one. +0x14 = tree name + "." (00B6E6D8) + name, +0x34 = the tree name (16
    /// bytes, strncpy); the tree from Get_HTree (asset manager vt+0x54): none -> 1. Its pivot count to +0x48, the frame
    /// count to +0x44, the rate as float (an unsigned FILD) to +0x4C, a zeroed channel set per pivot; then each sub-chunk:
    /// 0x202 a motion channel (0x24, 009C65A0 / 009C6650) placed by 009C3220 by its type when its pivot is in range, else
    /// freed; 0x203 a bit channel (0x18, 009C6760 / 009C67C0) placed as the visibility channel (+0x1C) when its pivot is
    /// in range and its type is 0, else (out of range) freed; a channel that fails to load frees the sets and returns 1.
    /// 0 at the end. Not in retail: a channel that no set takes, or whose place is taken again, is freed; retail loses it.</summary>
    public override int Load(EnbChunkLoadClass loader)
    {
        FreeSets();
        if (!loader.OpenChunk() || loader.CurChunkId() != 0x201) return 1;
        Span<byte> header = stackalloc byte[0x2C];
        if (loader.Read(header) != 0x2C) return 1;
        loader.CloseChunk();
        bool shift = BinaryPrimitives.ReadUInt32LittleEndian(header) < 0x30000;
        string name = EnbHTreeClass.CString(header.Slice(4, 16));
        string tree = EnbHTreeClass.CString(header.Slice(0x14, 16));
        Name = tree + "." + name;
        HierarchyName = tree;
        var hierarchy = EnbW3DAssetManager.Instance?.GetHTree(HierarchyName);
        if (hierarchy is null) return 1;
        NumPivots = hierarchy.PivotCount;
        NumFrames = BinaryPrimitives.ReadInt32LittleEndian(header[0x24..]);
        FrameRate = BinaryPrimitives.ReadUInt32LittleEndian(header[0x28..]);
        MakeSets(NumPivots);
        while (loader.OpenChunk())
        {
            uint id = loader.CurChunkId();
            if (id == 0x202)
            {
                var channel = EnbMotionChannelClass.Load(loader);
                if (channel == null) { FreeSets(); return 1; }
                if (shift) channel->Pivot++;
                // The pivot is a word of the file: never below 0. A turn has four numbers, every other channel one; the readers of a frame have room for
                // just these.
                if (channel->Type <= 6 && channel->VectorLength != (channel->Type == 6 ? 4 : 1))
                {
                    string what = $"{channel->VectorLength} numbers in a channel of type {channel->Type}";
                    EnbMotionChannelClass.Free(channel);
                    EnbChunkLoadClass.Refuse(what);
                }
                Place(channel);
            }
            else if (id == 0x203)
            {
                var channel = EnbBitChannelClass.Load(loader);
                if (channel == null) { FreeSets(); return 1; }
                if (shift) channel->Pivot++;
                if (channel->Pivot < NumPivots && channel->Type == 0)
                {
                    ref var set = ref Set(channel->Pivot);
                    EnbBitChannelClass.Free(set.Visibility);
                    set.Visibility = channel;
                }
                else EnbBitChannelClass.Free(channel);
            }
            loader.CloseChunk();
        }
        return 0;
    }

    /// <summary>009C3220(channel): by its type 0..6 into the pivot's X, Y, Z, XR, YR, ZR or Q slot; another type is not
    /// placed.</summary>
    private void Place(EnbMotionChannelClass* channel)
    {
        if (channel->Pivot >= NumPivots || channel->Type > 6)
        {
            EnbMotionChannelClass.Free(channel);
            return;
        }
        // The slots lie behind each other in the order of the types.
        var slot = &(&PivotChannels[channel->Pivot])->X + channel->Type;
        EnbMotionChannelClass.Free(*slot);
        *slot = channel;
    }
}

/// <summary>One pivot's channels in HRawAnimClass +0x50 (0x20 bytes, freed by 009C2B90): +0x00..+0x18 the motion channels
/// X, Y, Z, XR, YR, ZR, Q, +0x1C the visibility bit channel.</summary>
public unsafe struct EnbNodeMotionStruct
{
    public EnbMotionChannelClass* X, Y, Z, XR, YR, ZR, Q;
    /// <summary>+0x1C.</summary>
    public EnbBitChannelClass* Visibility;

    /// <summary>009C2B90.</summary>
    public void Free()
    {
        EnbMotionChannelClass.Free(X);
        EnbMotionChannelClass.Free(Y);
        EnbMotionChannelClass.Free(Z);
        EnbMotionChannelClass.Free(XR);
        EnbMotionChannelClass.Free(YR);
        EnbMotionChannelClass.Free(ZR);
        EnbMotionChannelClass.Free(Q);
        EnbBitChannelClass.Free(Visibility);
        this = default;
    }
}

/// <summary>MotionChannelClass (0x24, 009C65A0): +0x00 the pivot, +0x04 the type, +0x08 the vector length, +0x14 a
/// buffer only freed (never set, not here), +0x18 the frame data, +0x1C the first frame (-1), +0x20 the last frame (-1). It and its data are on
/// retail's heap.</summary>
public unsafe struct EnbMotionChannelClass
{
    public int Pivot, Type, VectorLength;
    /// <summary>+0x18.</summary>
    public float* Data;
    public int FirstFrame, LastFrame;

    /// <summary>AllocateMemory(0x24) and 009C65A0.</summary>
    public static EnbMotionChannelClass* Make()
    {
        var made = EnbRetailHeap.AllocateMemory<EnbMotionChannelClass>();
        *made = new EnbMotionChannelClass { FirstFrame = -1, LastFrame = -1 };
        return made;
    }

    /// <summary>009C65D0 (its data) and FreeMemory; nothing for none.</summary>
    public static void Free(EnbMotionChannelClass* channel)
    {
        if (channel == null) return;
        EnbRetailHeap.FreeMemory(channel->Data);
        EnbRetailHeap.FreeMemory(channel);
    }

    /// <summary>A new channel with what 009C6650 reads, none (and nothing left of it) when that gives false.</summary>
    public static EnbMotionChannelClass* Load(EnbChunkLoadClass loader)
    {
        var made = Make();
        if (made->Read(loader)) return made;
        Free(made);
        return null;
    }

    /// <summary>009C6650(loader): a 0x10-byte header (first frame, last frame, vector length, type, pivot as 16-bit words,
    /// then the first float); (last - first + 1) * length floats, the first from the header and the rest read (a short read
    /// frees them and gives false); the rest of the chunk skipped; 009C7710 (empty); true.</summary>
    private bool Read(EnbChunkLoadClass loader)
    {
        int length = (int)loader.CurChunkLength();
        Span<byte> header = stackalloc byte[0x10];
        if (loader.Read(header) != 0x10) return false;
        Type = BinaryPrimitives.ReadUInt16LittleEndian(header[6..]);
        LastFrame = BinaryPrimitives.ReadUInt16LittleEndian(header[2..]);
        FirstFrame = BinaryPrimitives.ReadUInt16LittleEndian(header);
        VectorLength = BinaryPrimitives.ReadUInt16LittleEndian(header[4..]);
        Pivot = BinaryPrimitives.ReadUInt16LittleEndian(header[8..]);
        int count = unchecked((LastFrame - FirstFrame + 1) * VectorLength);
        if (count < 1 || !loader.CanHold(count - 1, 4)) return false; // not in retail
        int rest = count * 4 - 4;
        Data = (float*)EnbRetailHeap.AllocateMemory((uint)count * 4);
        Data[0] = BinaryPrimitives.ReadSingleLittleEndian(header[0xC..]);
        if (loader.Read(new Span<byte>(Data + 1, rest)) != rest) return false;
        int left = length - 0x10 - rest;
        if (left != 0) loader.Seek(left);
        return true;
    }

    /// <summary>009C7720(frame, out): outside [first (+0x1C), last (+0x20)]: type 6 writes (0, 0, 0, 1), any other type
    /// only out[0] = 0. Inside, with float data (+0x18) out[k] = data[length * (frame - first) + k] for each of the
    /// vector length (+8) values; without it the 16-bit data (+0x14, scaled by +0x10 * 00B14744 plus +0xC) would be read,
    /// which no loader sets.</summary>
    public readonly void Evaluate(int frame, Span<float> output)
    {
        if (frame < FirstFrame || LastFrame < frame)
        {
            if (Type == 6)
            {
                output[0] = 0f; output[1] = 0f; output[2] = 0f; output[3] = 1f;
                return;
            }
            output[0] = 0f;
            return;
        }
        int at = frame - FirstFrame; // +0x14 read without a test
        for (int k = 0; k < VectorLength; k++) output[k] = Data[VectorLength * at + k];
    }
}

/// <summary>BitChannelClass (0x18, 009C6760): +0x00 the pivot, +0x04 the type, +0x08 the default value, +0x0C the first
/// frame (-1), +0x10 the last frame (-1), +0x14 the bits. It and its bits are on retail's heap.</summary>
public unsafe struct EnbBitChannelClass
{
    public int Pivot, Type, DefaultValue;
    public int FirstFrame, LastFrame;
    /// <summary>+0x14.</summary>
    public byte* Bits;

    /// <summary>AllocateMemory(0x18) and 009C6760.</summary>
    public static EnbBitChannelClass* Make()
    {
        var made = EnbRetailHeap.AllocateMemory<EnbBitChannelClass>();
        *made = new EnbBitChannelClass { FirstFrame = -1, LastFrame = -1 };
        return made;
    }

    /// <summary>009C6780 (its bits) and FreeMemory; nothing for none.</summary>
    public static void Free(EnbBitChannelClass* channel)
    {
        if (channel == null) return;
        EnbRetailHeap.FreeMemory(channel->Bits);
        EnbRetailHeap.FreeMemory(channel);
    }

    /// <summary>A new channel with what 009C67C0 reads, none (and nothing left of it) when that gives false.</summary>
    public static EnbBitChannelClass* Load(EnbChunkLoadClass loader)
    {
        var made = Make();
        if (made->Read(loader)) return made;
        Free(made);
        return null;
    }

    /// <summary>009C67C0(loader): a 10-byte header (first frame, last frame, type, pivot as 16-bit words, the default value
    /// byte, the first data byte); (last - first + 8) / 8 bytes, the first from the header and the rest read (a short
    /// read frees them and gives false); true.</summary>
    private bool Read(EnbChunkLoadClass loader)
    {
        Span<byte> header = stackalloc byte[10];
        if (loader.Read(header) != 10) return false;
        Type = BinaryPrimitives.ReadUInt16LittleEndian(header[4..]);
        LastFrame = BinaryPrimitives.ReadUInt16LittleEndian(header[2..]);
        Pivot = BinaryPrimitives.ReadUInt16LittleEndian(header[6..]);
        FirstFrame = BinaryPrimitives.ReadUInt16LittleEndian(header);
        DefaultValue = header[8];
        int count = (int)((uint)(LastFrame - FirstFrame + 8) >> 3);
        if (count < 1 || !loader.CanHold(count - 1)) return false; // not in retail
        Bits = (byte*)EnbRetailHeap.AllocateMemory((uint)count);
        Bits[0] = header[9];
        return count - 1 == 0 || loader.Read(new Span<byte>(Bits + 1, count - 1)) == count - 1;
    }
}
