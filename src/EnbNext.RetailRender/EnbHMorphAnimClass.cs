using System.Buffers.Binary;
using EnbNext.RetailMath;

namespace EnbNext.RetailRender;

/// <summary>HMorphAnimClass (0x70, 00986F10; vtable 00B13154, hashable 00B1314C): +0x14 the name "tree.anim" (char[32]),
/// +0x34 the animation name and +0x44 the tree name (char[16] each), +0x54 the frame count, +0x58 the frame rate (the
/// header's dword as read), +0x5C the channel count, +0x60 the tree's pivot count, +0x64 one pose animation per channel,
/// +0x68 one key vector per channel, +0x6C one dword per pivot.</summary>
public sealed unsafe class EnbHMorphAnimClass : EnbHAnimClass
{
    /// <summary>+0x14.</summary>
    public string Name = "";
    /// <summary>+0x34: read as a C string, so a 16-byte name runs on into the tree name at +0x44.</summary>
    public string AnimName = "";
    /// <summary>+0x44.</summary>
    public string HierarchyName = "";
    /// <summary>+0x54.</summary>
    public int FrameCount;
    /// <summary>+0x58: the header's dword at +0x28 stored unconverted (its readers are not traced).</summary>
    public uint FrameRateBits;
    /// <summary>+0x5C.</summary>
    public int ChannelCount;
    /// <summary>+0x60.</summary>
    public int PivotCount;
    /// <summary>+0x64: per channel the pose animation from Get_HAnim (asset manager vt+0x28); unset slots stay null.</summary>
    public EnbHAnimClass?[]? PoseAnims;
    /// <summary>+0x68: per channel a key vector (0x14 bytes each, vtable 00B13134).</summary>
    public EnbMorphKeyVectorClass[]? Keys;
    /// <summary>+0x6C: per pivot one dword, zeroed, then the 0x2C5 chunk's bytes; on retail's heap.</summary>
    public uint* PivotChannel { get; private set; }

    /// <summary>+0x6C: a 0 for each of so many pivots (+0x60).</summary>
    public void MakePivotChannel(int pivots)
    {
        EnbRetailHeap.FreeMemory(PivotChannel);
        PivotChannel = null;
        PivotChannel = (uint*)EnbRetailHeap.AllocateMemory(checked((uint)pivots * 4));
        PivotCount = pivots;
        new Span<uint>(PivotChannel, pivots).Clear();
    }

    /// <summary>vt+0x08 00987030: +0x14.</summary>
    public override string GetName() => Name;

    /// <summary>vt+0x10 00987050: +0x54.</summary>
    public override int GetNumFrames() => FrameCount;
    /// <summary>vt+0x14 00987060: +0x58 read as a float.</summary>
    public override float GetFrameRate() => BitConverter.UInt32BitsToSingle(FrameRateBits);
    /// <summary>vt+0x34 009870A0: +0x60.</summary>
    public override int GetNumPivots() => PivotCount;
    /// <summary>vt+0x38 00987090: true (MOV AL, 1).</summary>
    public override bool IsNodeMotionPresent(int pivot) => true;
    /// <summary>vt+0x30 00987080: always visible.</summary>
    public override bool GetVisibility(int pivot, float frame) => true;

    // The pivot's channel (+0x6C[pivot]) and its keys (+0x68 + channel * 0x14): the two pose frames and the blend
    // (00986CD0).
    private (EnbHAnimClass Pose, int A, int B, float F) KeysAt(int pivot, float frame)
    {
        if (PivotChannel == null || (uint)pivot >= (uint)PivotCount) throw new ArgumentOutOfRangeException(nameof(pivot)); // retail reads behind the array
        int channel = (int)PivotChannel[pivot];
        Keys![channel].Lookup(frame, out uint a, out uint b, out float fraction);
        return (PoseAnims![channel]!, (int)a, (int)b, fraction);
    }

    /// <summary>vt+0x1C 00988360: the pivot's channel keys at the frame (00986CD0) give pose frames a, b and the blend f;
    /// the channel's pose animation (+0x64) gives its translations at a and b (vt+0x1C, each frame an integer loaded as a
    /// float); per axis (tb - ta) * f + ta.</summary>
    public override System.Numerics.Vector3 GetTranslation(int pivot, float frame)
    {
        var (pose, a, b, fraction) = KeysAt(pivot, frame);
        var ta = pose.GetTranslation(pivot, a);
        var tb = pose.GetTranslation(pivot, b);
        return new((tb.X - ta.X) * fraction + ta.X, (tb.Y - ta.Y) * fraction + ta.Y, (tb.Z - ta.Z) * fraction + ta.Z);
    }

    /// <summary>vt+0x24 00988410: the same keys; the pose animation's orientations at a and b (vt+0x24) slerped by f
    /// (008D2030).</summary>
    public override System.Numerics.Quaternion GetOrientation(int pivot, float frame)
    {
        var (pose, a, b, fraction) = KeysAt(pivot, frame);
        return EnbQuaternionSlerp.Slerp(pose.GetOrientation(pivot, a), pose.GetOrientation(pivot, b), fraction);
    }

    /// <summary>vt+0x2C 009884A0: the slerped orientation (as vt+0x24) as the matrix (008D2C10), the translation lerped
    /// (as vt+0x1C) into M14 / M24 / M34.</summary>
    public override EnbMatrix3D GetTransform(int pivot, float frame)
    {
        var (pose, a, b, fraction) = KeysAt(pivot, frame);
        var m = EnbMatrix3D.FromQuaternion(EnbQuaternionSlerp.Slerp(pose.GetOrientation(pivot, a), pose.GetOrientation(pivot, b), fraction));
        var ta = pose.GetTranslation(pivot, a);
        var tb = pose.GetTranslation(pivot, b);
        m.M14 = (tb.X - ta.X) * fraction + ta.X;
        m.M24 = (tb.Y - ta.Y) * fraction + ta.Y;
        m.M34 = (tb.Z - ta.Z) * fraction + ta.Z;
        return m;
    }

    /// <summary>00987CC0(loader): 00987180 frees the arrays; one chunk opened, a 0x30-byte header read (version, the name
    /// at +0x04, the tree name at +0x14, the frame count +0x24, the rate +0x28, the channel count +0x2C) and closed, its
    /// id and the reads unchecked. +0x34 / +0x44 by strncpy (16), +0x14 = tree name + "." (00B6E6D8) + name; Get_HTree
    /// (asset manager vt+0x54) of the tree name: none -> 1. +0x60 the tree's pivot count, then the frame count, channel
    /// count and rate; +0x64 channel-count pointers, +0x68 channel-count key vectors, +0x6C pivot-count dwords zeroed.
    /// Then each chunk: 0x2C2 opens a sub-chunk read whole as the pose name, Get_HAnim of it to +0x64[i], then a second
    /// sub-chunk read as 8-byte keys into vector i (reset 009889B0(1), +0x10 = 0, appended, growing by 00988A80), i + 1;
    /// 0x2C5 reads its whole length into +0x6C. 0.</summary>
    public override int Load(EnbChunkLoadClass loader)
    {
        Destruct();
        loader.OpenChunk();
        Span<byte> header = stackalloc byte[0x30];
        loader.Read(header);
        loader.CloseChunk();
        // +0x14..+0x5B as retail's object holds them: +0x34 / +0x44 the two strncpy'd names back to back, +0x54 still 0
        // (00986F10). strcpy(+0x14, +0x44), strcat ".", strcat(+0x14, +0x34): a name of 0x20 bytes or more runs on from
        // +0x14 into +0x34 / +0x44 (the strcat copies forward behind its source), and the names read back from there.
        Span<byte> fields = stackalloc byte[0x48];
        for (int f = 0; f < 2; f++) // strncpy 16: up to the first 0, the rest of the 16 zeroed
            for (int i = 0, z = 0; i < 0x10; i++) { if (header[4 + f * 0x10 + i] == 0) z = 1; fields[0x20 + f * 0x10 + i] = z != 0 ? (byte)0 : header[4 + f * 0x10 + i]; }
        int at = 0;
        for (int i = 0x30; ; i++) { fields[at++] = fields[i]; if (fields[i] == 0) break; }
        fields[at - 1] = (byte)'.';
        fields[at] = 0;
        int animLength = fields[0x20..].IndexOf((byte)0);
        for (int i = 0; i <= animLength; i++) fields[at + i] = fields[0x20 + i];
        Name = EnbHTreeClass.CString(fields);
        AnimName = EnbHTreeClass.CString(fields[0x20..]);
        HierarchyName = EnbHTreeClass.CString(fields[0x30..]);
        var tree = EnbW3DAssetManager.Instance?.GetHTree(HierarchyName);
        if (tree is null) return 1;
        PivotCount = tree.PivotCount;
        FrameCount = BinaryPrimitives.ReadInt32LittleEndian(header[0x24..]);
        ChannelCount = BinaryPrimitives.ReadInt32LittleEndian(header[0x2C..]);
        FrameRateBits = BinaryPrimitives.ReadUInt32LittleEndian(header[0x28..]);
        if (!loader.CanHold(ChannelCount, 8)) // a channel is a chunk; not in retail
        {
            ChannelCount = 0;
            return 1;
        }
        PoseAnims = new EnbHAnimClass?[ChannelCount];
        Keys = new EnbMorphKeyVectorClass[ChannelCount];
        for (int i = 0; i < ChannelCount; i++) Keys[i] = new EnbMorphKeyVectorClass();
        MakePivotChannel(PivotCount);
        Span<byte> name = stackalloc byte[0x100], entry = stackalloc byte[8];
        int channel = 0;
        while (loader.OpenChunk())
        {
            uint id = loader.CurChunkId();
            if (id == 0x2C2)
            {
                // Not in retail: a channel more than the header says, or a name or keys that are not there, is a bad file.
                if (channel >= ChannelCount || !loader.OpenChunk() || !loader.CanHold(loader.CurChunkLength())) return 1;
                int length = (int)loader.CurChunkLength();
                var text = length <= name.Length ? name[..length] : new byte[length];
                loader.Read(text);
                loader.CloseChunk();
                PoseAnims[channel] = EnbW3DAssetManager.Instance!.GetHAnim(EnbHTreeClass.CString(text));
                // Every pivot is asked of the pose, without a test whether there is one or whether it has so many. Not in retail.
                if (PoseAnims[channel] is not { } pose || pose.GetNumPivots() < PivotCount) EnbChunkLoadClass.Refuse("the pose " + EnbHTreeClass.CString(text) + " is not there or has too few pivots");
                if (!loader.OpenChunk() || loader.CurChunkLength() < 8) return 1;
                var keys = Keys[channel];
                keys.Reset(true);
                keys.Field10 = 0;
                for (uint n = loader.CurChunkLength() >> 3; n != 0; n--)
                {
                    if (loader.Read(entry) != 8) return 1; // not tested in retail
                    keys.Append(BinaryPrimitives.ReadUInt32LittleEndian(entry), BinaryPrimitives.ReadUInt32LittleEndian(entry[4..]));
                }
                keys.Field10 = 0;
                loader.CloseChunk();
                channel++;
            }
            else if (id == 0x2C5)
            {
                if (!loader.FitsInto(PivotCount * 4)) return 1; // not in retail
                // The read goes into +0x6C in place: bytes past the chunk keep their values.
                loader.Read(new Span<byte>(PivotChannel, (int)loader.CurChunkLength()));
            }
            loader.CloseChunk();
        }
        // Each pivot is moved by the channel this names; the keys of a channel are frames of its pose, whose own reader holds them to its range.
        if (channel < ChannelCount) EnbChunkLoadClass.Refuse($"{channel} of {ChannelCount} channels");
        foreach (uint of in new ReadOnlySpan<uint>(PivotChannel, PivotCount)) if (of >= (uint)ChannelCount) EnbChunkLoadClass.Refuse($"channel {of} of {ChannelCount}");
        return 0;
    }

    /// <summary>00987B90(count, poses) (thiscall RET 8): 00987180 (the arrays freed, as <see cref="Destruct"/>); +0x5C
    /// = count; poses null -> 1. Else +0x54 = 0, +0x58 = poses[0] vt+0x14 (the frame rate stored as a float), +0x60 =
    /// poses[0] vt+0x34 (its pivot count); +0x64 = count pointers copied from poses (no reference added: the morph owns
    /// the references Get_HAnim handed out); +0x68 = count key vectors (vtable 00B13140 then 00B13134, +4..+0x10 = 0;
    /// the array-new count before them); +0x6C = pivot-count dwords zeroed; per pivot p: +0x6C[p] = 0, then for each
    /// channel c in order whose pose vt+0x38 (IsNodeMotionPresent(p)) is set, +0x6C[p] = c (the last such channel
    /// wins). Returns 0.</summary>
    public int CreateFromPoses(int count, EnbHAnimClass?[]? poses)
    {
        Destruct();
        ChannelCount = count;
        if (poses is null) return 1;
        FrameCount = 0;
        FrameRateBits = BitConverter.SingleToUInt32Bits(poses[0]!.GetFrameRate());
        PivotCount = poses[0]!.GetNumPivots();
        PoseAnims = new EnbHAnimClass?[ChannelCount];
        for (int i = 0; i < ChannelCount; i++) PoseAnims[i] = poses[i];
        Keys = new EnbMorphKeyVectorClass[ChannelCount];
        for (int i = 0; i < ChannelCount; i++) Keys[i] = new EnbMorphKeyVectorClass();
        MakePivotChannel(PivotCount);
        for (int p = 0; p < PivotCount; p++)
        {
            PivotChannel[p] = 0;
            for (int c = 0; c < ChannelCount; c++)
                if (PoseAnims[c]!.IsNodeMotionPresent(p)) PivotChannel[p] = (uint)c;
        }
        return 0;
    }

    /// <summary>009886B0 (fastcall): per channel of +0x5C its key vector (+0x68 + i * 0x14): the count 0; a capacity / 4 (CDQ /
    /// AND 3 / SAR: the C division) above 0 -> vt+0x04 (0); +0x10 = 0. Then +0x54 = 0.</summary>
    public void ClearKeys()
    {
        for (int i = 0; i < ChannelCount; i++)
        {
            var keys = Keys![i];
            keys.Reset(true);
            keys.Field10 = 0;
        }
        FrameCount = 0;
    }

    /// <summary>00988610(channel, frame, value) (thiscall RET 0xC): the channel's key vector (+0x68 + channel * 0x14): the count at
    /// or past the capacity -> vt+0x04 of capacity / 4 + capacity, at least capacity + 4, below 1 -> 0 (false: no entry); the entry
    /// (frame, value) appended. Then FILD +0x54, FILD qword (frame, 0), FST float t, FCOMP (TEST AH,0x41): the frame above +0x54 ->
    /// __ftol of t (the float), else of +0x54; into +0x54.</summary>
    public void AddKey(int channel, int frame, int value)
    {
        Keys![channel].Append((uint)frame, (uint)value);
        uint key = (uint)frame;
        float t = key;
        if ((double)key > FrameCount)
            FrameCount = (int)EnbX87.Ftol(t);
    }

    /// <summary>vt+4 009870B0 over 00987180: with +0x64, each pose animation of the +0x5C channels released when set and
    /// its slot cleared, the array freed; the +0x68 key vectors destroyed from the last and freed; +0x6C freed.</summary>
    protected override void Destruct()
    {
        if (PoseAnims is { } poses)
        {
            for (int i = 0; i < ChannelCount; i++)
            {
                poses[i]?.ReleaseRef();
                poses[i] = null;
            }
            PoseAnims = null;
        }
        if (Keys is { } keys) for (int i = keys.Length - 1; i >= 0; i--) keys[i]?.Free();
        Keys = null;
        EnbRetailHeap.FreeMemory(PivotChannel);
        PivotChannel = null;
    }
}

/// <summary>The morph key vector (0x14, vtable 00B13134 over 00B13140): +0x04 the entries (8 bytes each: the morph frame,
/// then the pose frame), +0x08 the capacity, +0x0C the count, +0x10 the cached search index.</summary>
public sealed unsafe class EnbMorphKeyVectorClass
{
    /// <summary>One 8-byte entry: the morph frame (unsigned) and the pose frame 00986CD0 hands to the pose animation.</summary>
    public struct Entry
    {
        public uint First, Second;
    }

    /// <summary>+0x04 (null when the capacity is 0), on retail's heap.</summary>
    public Entry* Data { get; private set; }
    /// <summary>+0x08.</summary>
    public int Capacity;
    /// <summary>+0x0C.</summary>
    public int Count;
    /// <summary>+0x10: the index 00986DA0 starts from (set to 0 around each fill by 00987CC0).</summary>
    public int Field10;

    /// <summary>The destructor (vtable 00B13134): the entries freed.</summary>
    public void Free()
    {
        EnbRetailHeap.FreeMemory(Data);
        Data = null;
        Capacity = 0;
        Count = 0;
    }

    /// <summary>009889B0(free): count 0; with free and a capacity / 4 above 0, Resize(0).</summary>
    public void Reset(bool free)
    {
        Count = 0;
        if (free && Capacity / 4 > 0) Resize(0);
    }

    /// <summary>vt+0x04 009888E0(capacity): unchanged capacity keeps the buffer; below 1 frees it (capacity 0); else a new
    /// zeroed buffer with min(old, new) entries copied. The count is clamped to the capacity. True.</summary>
    public bool Resize(int capacity)
    {
        if (capacity != Capacity)
        {
            if (capacity < 1)
            {
                Capacity = 0;
                EnbRetailHeap.FreeMemory(Data);
                Data = null;
            }
            else
            {
                var grown = (Entry*)EnbRetailHeap.AllocateMemory(checked((uint)capacity * (uint)sizeof(Entry)));
                new Span<Entry>(grown, capacity).Clear();
                if (Data != null) new ReadOnlySpan<Entry>(Data, Math.Min(capacity, Capacity)).CopyTo(new Span<Entry>(grown, capacity));
                EnbRetailHeap.FreeMemory(Data);
                Capacity = capacity;
                Data = grown;
            }
        }
        if (Capacity < Count) Count = Capacity;
        return true;
    }

    /// <summary>00988A80(needed): the new capacity is capacity + capacity / 4, at least capacity + 4 and at least needed;
    /// Resize (vt+0x04) to it.</summary>
    public bool Grow(int needed)
    {
        int capacity = Capacity / 4 + Capacity;
        if (capacity <= Capacity + 4) capacity = Capacity + 4;
        if (capacity <= needed) capacity = needed;
        return Resize(capacity);
    }

    /// <summary>The add inlined in 00987CC0: below the capacity, or once Grow(0) gives true, the entry goes to Data[count]
    /// and the count + 1.</summary>
    public void Append(uint first, uint second)
    {
        if (Count < Capacity || Grow(0))
        {
            Data[Count] = new Entry { First = first, Second = second };
            Count++;
        }
    }

    /// <summary>00986CD0(frame, out a, out b, out f): a frame below 0.0f gives the first entry's pose frame twice and 0; a
    /// frame at or past the last entry's morph frame (compared exactly) the last pose frame twice and 0; else i =
    /// 00986DA0(frame), a = entry i's pose frame, b = entry i + 1's, f = (frame - frame_i) / (int)(frame_i+1 - frame_i),
    /// the subtraction and the FIDIV each rounded to float.</summary>
    public void Lookup(float frame, out uint a, out uint b, out float fraction)
    {
        if (Count < 1) throw new InvalidOperationException("no keys"); // retail reads what is not there
        var data = Data;
        if (frame < 0f)
        {
            a = b = data[0].Second;
            fraction = 0f;
            return;
        }
        if ((double)data[Count - 1].First <= frame)
        {
            a = b = data[Count - 1].Second;
            fraction = 0f;
            return;
        }
        int i = Search(frame);
        a = data[i].Second;
        b = data[i + 1].Second;
        float numerator = EnbX87.AddToFloat(frame, -(double)data[i].First);
        fraction = numerator / (float)(int)(data[i + 1].First - data[i].First);
    }

    /// <summary>00986DA0(frame): from the cached index (+0x10): when its frame is at or before the frame, it answers
    /// when it is the last or the next entry's frame is past the frame; else the next is cached and answers when it is
    /// the last or the one after is past the frame. Otherwise 00986E70, cached. Frames compare exactly (FILD qword).</summary>
    public int Search(float frame)
    {
        var data = Data;
        int cached = Field10;
        if ((double)data[cached].First <= frame)
        {
            int last = Count - 1;
            if (cached == last) return cached;
            int next = cached + 1;
            if (!((double)data[cached + 1].First <= frame)) return cached;
            Field10 = next;
            if (next == last) return next;
            if (!((double)data[next + 1].First <= frame)) return next;
        }
        Field10 = BinarySearch(frame);
        return Field10;
    }

    /// <summary>00986E70(frame): 0 when the first entry is past the frame; count - 1 when the last is at or before it; else
    /// lo = 0, hi = count, while hi - lo != 1: mid = ((hi - lo) &gt;&gt; 1) + lo, at or before the frame lo = mid, else hi =
    /// mid; lo.</summary>
    public int BinarySearch(float frame)
    {
        var data = Data;
        if (!((double)data[0].First <= frame)) return 0;
        if ((double)data[Count - 1].First <= frame) return Count - 1;
        int lo = 0, hi = Count, width = Count;
        while (width != 1)
        {
            int mid = (width >> 1) + lo;
            if ((double)data[mid].First <= frame) lo = mid; else hi = mid;
            width = hi - lo;
        }
        return lo;
    }
}
