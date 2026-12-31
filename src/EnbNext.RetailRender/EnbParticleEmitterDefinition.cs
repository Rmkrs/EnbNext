using System.Buffers.Binary;
using System.Numerics;

namespace EnbNext.RetailRender;

/// <summary>ParticleEmitterDefClass (0x2DC, vtable 00B10920, 80 slots +0..+0x13C; +0x140 is the prototype vtable
/// 00B10A60). The plain data +0x0C..+0x247 (the 0x14C W3dEmitterInfoStruct at +0x18, the 0x7C W3dEmitterInfoStructV2 at
/// +0x164, the dwords +0x1E0..+0x207 and the line properties +0x208..+0x247) is kept as the retail bytes, read and
/// written at the retail offsets, so a later Save writes what Load read; the key arrays +0x248..+0x2D3 and the two
/// randomizers +0x2D4 / +0x2D8 are managed members.</summary>
public sealed class EnbParticleEmitterDefinition
{
    /// <summary>The retail bytes +0..+0x247 (+0..+0xB unused here: the vtable and the strings +4 / +8 are members).</summary>
    public readonly byte[] Data = new byte[0x248];

    /// <summary>+4: the name (strdup; 00914F20).</summary>
    public string? Name;
    /// <summary>+8: the user string (strdup; 00914EF0).</summary>
    public string? UserString;

    /// <summary>+0x248..+0x26B: the colour keys (start, random, count, times, values).</summary>
    public EnbParticleProperty<Vector3> Color = new();
    /// <summary>+0x26C..+0x27F: the opacity keys.</summary>
    public EnbParticleProperty<float> Opacity = new();
    /// <summary>+0x280..+0x293: the size keys.</summary>
    public EnbParticleProperty<float> Size = new();
    /// <summary>+0x294..+0x2A7: the rotation keys.</summary>
    public EnbParticleProperty<float> Rotation = new();
    /// <summary>+0x2A8: the orientation random.</summary>
    public float OrientationRandom;
    /// <summary>+0x2AC..+0x2BF: the frame keys.</summary>
    public EnbParticleProperty<float> Frame = new();
    /// <summary>+0x2C0..+0x2D3: the blur time keys.</summary>
    public EnbParticleProperty<float> BlurTime = new();
    /// <summary>+0x2D4: the creation volume randomizer.</summary>
    public EnbVector3Randomizer? CreationVolume;
    /// <summary>+0x2D8: the velocity randomizer.</summary>
    public EnbVector3Randomizer? VelocityRandomizer;

    /// <summary>00914310: +4..+0x10 = 0, the shader +0x14 = 0x8441B, +0x2A8 = 0, the randomizers null, vtable 00B10920;
    /// +0x18 (0x53 dwords), +0x164 (0x1F), +0x1E0 (10), +0x248 (9), +0x26C..+0x2A4 and +0x2AC..+0x2D0 one by one, then
    /// +0x208 (0x10 dwords) zeroed.</summary>
    public EnbParticleEmitterDefinition()
    {
        SetU32(0x14, 0x8441B);
    }

    public int GetI32(int offset) => BinaryPrimitives.ReadInt32LittleEndian(Data.AsSpan(offset));
    public uint GetU32(int offset) => BinaryPrimitives.ReadUInt32LittleEndian(Data.AsSpan(offset));
    public float GetF32(int offset) => BitConverter.Int32BitsToSingle(GetI32(offset));
    public void SetI32(int offset, int value) => BinaryPrimitives.WriteInt32LittleEndian(Data.AsSpan(offset), value);
    public void SetU32(int offset, uint value) => BinaryPrimitives.WriteUInt32LittleEndian(Data.AsSpan(offset), value);
    // MOV copies: the float's bits as they are.
    public void SetF32(int offset, float value) => SetI32(offset, BitConverter.SingleToInt32Bits(value));

    /// <summary>+0xC.</summary>
    public uint Value0C => GetU32(0xC);
    /// <summary>+0x14: the shader bits (0x8441B from the constructor).</summary>
    public uint ShaderBits => GetU32(0x14);
    /// <summary>+0x18: the texture file name (char[260], up to its NUL).</summary>
    public string TextureFilename => CString(0x18, 260);
    public float Lifetime => GetF32(0x124);
    public float EmissionRate => GetF32(0x128);
    public float MaxEmissions => GetF32(0x12C);
    public float FadeTime => GetF32(0x138);
    public float Gravity => GetF32(0x13C);
    public float Elasticity => GetF32(0x140);
    public Vector3 Velocity => new(GetF32(0x144), GetF32(0x148), GetF32(0x14C));
    public Vector3 Acceleration => new(GetF32(0x150), GetF32(0x154), GetF32(0x158));
    public uint BurstSize => GetU32(0x164);
    public float OutwardVelocity => GetF32(0x1A8);
    public float VelocityInherit => GetF32(0x1AC);
    public uint RenderMode => GetU32(0x1C0);
    public uint FrameMode => GetU32(0x1C4);
    /// <summary>+0x1E0 (vt+0x48).</summary>
    public uint Value1E0 => GetU32(0x1E0);
    /// <summary>+0x1E4 (vt+0x4C), a byte.</summary>
    public bool Flag1E4 => Data[0x1E4] != 0;
    /// <summary>+0x208: the line flags (bits 0..3, the mapping mode in the top byte).</summary>
    public uint LineFlags => GetU32(0x208);
    public uint LineSubdivisionLevel => GetU32(0x20C);
    public float LineNoiseAmplitude => GetF32(0x210);
    public float LineMergeAbortFactor => GetF32(0x214);
    public float LineTextureTileFactor => GetF32(0x218);
    public float LineUPerSec => GetF32(0x21C);
    public float LineVPerSec => GetF32(0x220);

    /// <summary>The volume randomizer entry at +0x168 (creation) or +0x188 (velocity) as its four dwords.</summary>
    public EnbW3dVolumeRandomizer GetVolumeEntry(int offset) => new()
    {
        ClassId = GetI32(offset), Value1 = GetI32(offset + 4), Value2 = GetI32(offset + 8), Value3 = GetI32(offset + 0xC),
    };

    private void SetVolumeEntry(int offset, in EnbW3dVolumeRandomizer entry)
    {
        SetI32(offset, entry.ClassId);
        SetI32(offset + 4, entry.Value1);
        SetI32(offset + 8, entry.Value2);
        SetI32(offset + 0xC, entry.Value3);
    }

    private string CString(int offset, int max)
    {
        int n = Data.AsSpan(offset, max).IndexOf((byte)0);
        return System.Text.Encoding.Latin1.GetString(Data, offset, n < 0 ? max : n);
    }

    /// <summary>vt+0 = 009146C0(flags): 009147E0 (vtable 00B10920; +4 and +8 freed and cleared; the keys 00914CF0; the
    /// randomizers +0x2D4 then +0x2D8 deleted through vt+0 (1) and cleared); flag bit 0 frees the block (GC).</summary>
    public void ScalarDeletingDestructor(int flags)
    {
        Name = null;
        UserString = null;
        FreeKeys();
        if (CreationVolume is not null)
        {
            CreationVolume.ScalarDeletingDestructor(1);
            CreationVolume = null;
        }
        if (VelocityRandomizer is not null)
        {
            VelocityRandomizer.ScalarDeletingDestructor(1);
            VelocityRandomizer = null;
        }
    }

    /// <summary>vt+0x13C = 00914CF0: the six key counts (+0x260, +0x274, +0x288, +0x29C, +0x2B4, +0x2C8) zeroed, then
    /// each key array (times, values) freed and cleared; the starts and randoms stay.</summary>
    public void FreeKeys()
    {
        Color.NumKeyFrames = 0;
        Opacity.NumKeyFrames = 0;
        Size.NumKeyFrames = 0;
        Rotation.NumKeyFrames = 0;
        Frame.NumKeyFrames = 0;
        BlurTime.NumKeyFrames = 0;
        Color.KeyTimes = null; Color.Values = null;
        Opacity.KeyTimes = null; Opacity.Values = null;
        Size.KeyTimes = null; Size.Values = null;
        Rotation.KeyTimes = null; Rotation.Values = null;
        Frame.KeyTimes = null; Frame.Values = null;
        BlurTime.KeyTimes = null; BlurTime.Values = null;
    }

    /// <summary>vt+0xC = 00914F20(name): the old +4 freed, then strdup (a null argument faults in retail).</summary>
    public void SetName(string name) { _ = name.Length; Name = name; } // strdup reads the name: a null one faults there

    /// <summary>vt+0x90 = 00914EF0(text): the old +8 freed, then strdup (a null argument faults in retail).</summary>
    public void SetUserString(string text) { _ = text.Length; UserString = text; } // strdup reads the text: a null one faults there

    /// <summary>vt+0x10 = 00914400: +0x1C0.</summary>
    public void SetRenderMode(uint mode) => SetU32(0x1C0, mode);
    /// <summary>vt+0x14 = 00914410: +0x1C4.</summary>
    public void SetFrameMode(uint mode) => SetU32(0x1C4, mode);

    /// <summary>vt+0x18 = 00914F50(name): lstrcpyA into +0x18 (char[260]; a longer name runs on into the fields after it,
    /// as retail's copy does; past the object the index faults), then vt+0x138.</summary>
    public void SetTextureFilename(string name)
    {
        var bytes = System.Text.Encoding.Latin1.GetBytes(name);
        bytes.CopyTo(Data, 0x18);
        Data[0x18 + bytes.Length] = 0;
        NormalizeFilename();
    }

    /// <summary>vt+0x138 = 00914F70: +0x18 copied to a 260-byte local; with a '\' (strrchr) the text after the last one
    /// is copied back to +0x18 (lstrcpyA: up to its NUL; the bytes past it stay).</summary>
    public void NormalizeFilename()
    {
        // lstrcpyA copies +0x18 up to its NUL: a name run on past 260 bytes is copied whole (retail's local then runs
        // on into its own frame); with no NUL in the object the slice faults.
        int len = Data.AsSpan(0x18).IndexOf((byte)0);
        var local = Data.AsSpan(0x18, len + 1).ToArray();
        if (len == 0) return;
        int slash = Array.LastIndexOf(local, (byte)'\\', len - 1);
        if (slash < 0) return;
        int n = len - slash - 1;
        Array.Copy(local, slash + 1, Data, 0x18, n);
        Data[0x18 + n] = 0;
    }

    /// <summary>vt+0x1C = 00914420: +0x124.</summary>
    public void SetLifetime(float v) => SetF32(0x124, v);
    /// <summary>vt+0x20 = 00914430: +0x128. A rate above <see cref="EnbParticleEmitterClass.MostRate"/> is reported and becomes that (not in retail).</summary>
    public void SetEmissionRate(float v)
    {
        if (EnbParticleEmitterClass.RateFault(ref v) is { } fault) EnbParticleEmitterClass.Tell(fault);
        SetF32(0x128, v);
    }

    // The same for the rate the file has; one that is not above 0 or not a number is told too, and stays.
    private void CheckRate(EnbChunkLoadClass loader)
    {
        float rate = EmissionRate;
        if (EnbParticleEmitterClass.RateFault(ref rate) is { } fault)
        {
            loader.Report(fault);
            SetF32(0x128, rate);
        }
        else if (!(rate > 0f)) loader.Report(FormattableString.Invariant($"an emission rate of {rate}, one step a second is taken"));
    }

    /// <summary>vt+0x24 = 00914440: +0x12C.</summary>
    public void SetMaxEmissions(float v) => SetF32(0x12C, v);
    /// <summary>vt+0x28 = 00914450: +0x138.</summary>
    public void SetFadeTime(float v) => SetF32(0x138, v);
    /// <summary>vt+0x2C = 00914460: +0x13C.</summary>
    public void SetGravity(float v) => SetF32(0x13C, v);
    /// <summary>vt+0x30 = 00914470: +0x140.</summary>
    public void SetElasticity(float v) => SetF32(0x140, v);
    /// <summary>vt+0x34 = 00914480(&amp;v): +0x144..+0x14C, three dword copies.</summary>
    public void SetVelocity(Vector3 v) { SetF32(0x144, v.X); SetF32(0x148, v.Y); SetF32(0x14C, v.Z); }
    /// <summary>vt+0x38 = 009144B0(&amp;v): +0x150..+0x158.</summary>
    public void SetAcceleration(Vector3 v) { SetF32(0x150, v.X); SetF32(0x154, v.Y); SetF32(0x158, v.Z); }
    /// <summary>vt+0x3C = 009144E0: +0x164.</summary>
    public void SetBurstSize(uint v) => SetU32(0x164, v);
    /// <summary>vt+0x40 = 009144F0: +0x1A8.</summary>
    public void SetOutwardVelocity(float v) => SetF32(0x1A8, v);
    /// <summary>vt+0x44 = 00914500: +0x1AC.</summary>
    public void SetVelocityInherit(float v) => SetF32(0x1AC, v);
    /// <summary>vt+0x48 = 00914510: +0x1E0.</summary>
    public void SetValue1E0(uint v) => SetU32(0x1E0, v);
    /// <summary>vt+0x4C = 00914520(byte): +0x1E4 = (arg != 0).</summary>
    public void SetFlag1E4(byte v) => Data[0x1E4] = (byte)(v != 0 ? 1 : 0);

    /// <summary>vt+0x50 = 00914540(&amp;shader): 009958B0(shader, +0x1B0).</summary>
    public void SetShader(uint shader) => ShaderToStruct(shader, Data.AsSpan(0x1B0, 0x10));

    /// <summary>009958B0(&amp;shader, out) (cdecl): the 16 bytes +2..+4, +6, +8..+0xF = 0, +0 = 3, +1 = +5 =
    /// +7 = 1; then +0 = bits &amp; 7, +1 = (bits &gt;&gt; 3) &amp; 1, +3 = (bits &gt;&gt; 5) &amp; 7, +5 = (bits &gt;&gt;
    /// 10) &amp; 7, +6 = (bits &gt;&gt; 13) &amp; 1, +7 = (bits &gt;&gt; 14) &amp; 3, +8 = (bits &gt;&gt; 16) &amp; 1, +0xC
    /// = (bits &gt;&gt; 18) &amp; 1, +0xD = (bits &gt;&gt; 20) &amp; 0xF, +0xE = (bits &gt;&gt; 24) &amp; 7.</summary>
    public static void ShaderToStruct(uint bits, Span<byte> o)
    {
        o[2] = o[3] = o[4] = o[6] = 0;
        o[8] = o[9] = o[10] = o[11] = o[12] = o[13] = o[14] = o[15] = 0;
        o[0] = 3;
        o[1] = o[5] = o[7] = 1;
        o[0] = (byte)(bits & 7);
        o[1] = (byte)((bits >> 3) & 1);
        o[3] = (byte)((bits >> 5) & 7);
        o[5] = (byte)((bits >> 10) & 7);
        o[6] = (byte)((bits >> 13) & 1);
        o[7] = (byte)((bits >> 14) & 3);
        o[8] = (byte)((bits >> 16) & 1);
        o[12] = (byte)((bits >> 18) & 1);
        o[13] = (byte)((bits >> 20) & 0xF);
        o[14] = (byte)((bits >> 24) & 7);
    }

    /// <summary>vt+0x54 = 00914EA0(randomizer): the old +0x2D4 deleted through vt+0 (1) and cleared; +0x2D4 = the
    /// argument; when not null vt+0x12C (009156D0) writes it into the entry +0x168.</summary>
    public void SetCreationVolume(EnbVector3Randomizer? randomizer)
    {
        if (CreationVolume is not null)
        {
            CreationVolume.ScalarDeletingDestructor(1);
            CreationVolume = null;
        }
        CreationVolume = randomizer;
        if (randomizer is not null)
        {
            var entry = GetVolumeEntry(0x168);
            EnbVector3Randomizer.ToRecord(randomizer, ref entry);
            SetVolumeEntry(0x168, entry);
        }
    }

    /// <summary>vt+0x58 = 00914E50(randomizer): the same on +0x2D8 and the entry +0x188.</summary>
    public void SetVelocityRandomizer(EnbVector3Randomizer? randomizer)
    {
        if (VelocityRandomizer is not null)
        {
            VelocityRandomizer.ScalarDeletingDestructor(1);
            VelocityRandomizer = null;
        }
        VelocityRandomizer = randomizer;
        if (randomizer is not null)
        {
            var entry = GetVolumeEntry(0x188);
            EnbVector3Randomizer.ToRecord(randomizer, ref entry);
            SetVolumeEntry(0x188, entry);
        }
    }

    /// <summary>vt+0x128 = 009155F0 (EnbVector3Randomizer.FromRecord) on the entry at the offset.</summary>
    public EnbVector3Randomizer? RandomizerFromEntry(int offset) => EnbVector3Randomizer.FromRecord(GetVolumeEntry(offset));

    // The key getters 00917050..009173A0 fill the caller's stack ParticlePropertyStruct (start, random, count) with heap
    // copies of the key arrays. Their two callers read the copy and free it: 0097D910 hands it to the buffer setters,
    // which copy again; 006ED130 scales the key times and writes every set back through the setters 00916AB0..00916F70
    // before anything else reads the definition. Without an allocation for each call the getters hand out the
    // definition's own property (its storage read in place) and a setter given that same property keeps it as it is: the
    // end state of both callers is retail's.

    // The key setters 00916AB0..00916F70: the old arrays freed and cleared; start, random and count copied; count not 0:
    // new arrays with the argument's times and values copied (count each).
    private static void CopyIn<T>(EnbParticleProperty<T> target, EnbParticleProperty<T> source) where T : struct
    {
        if (ReferenceEquals(target, source)) return;
        target.KeyTimes = null;
        target.Values = null;
        target.Start = source.Start;
        target.Rand = source.Rand;
        target.NumKeyFrames = source.NumKeyFrames;
        if (source.NumKeyFrames != 0)
        {
            target.KeyTimes = source.KeyTimes![..(int)source.NumKeyFrames];
            target.Values = source.Values![..(int)source.NumKeyFrames];
        }
    }

    /// <summary>vt+0x5C = 00917050(out): the colour keys.</summary>
    public EnbParticleProperty<Vector3> GetColorKeyframes() => Color;
    /// <summary>vt+0x60 = 00917120(out): the opacity keys.</summary>
    public EnbParticleProperty<float> GetOpacityKeyframes() => Opacity;
    /// <summary>vt+0x64 = 009171C0(out): the size keys.</summary>
    public EnbParticleProperty<float> GetSizeKeyframes() => Size;
    /// <summary>vt+0x68 = 00917260(out): the rotation keys.</summary>
    public EnbParticleProperty<float> GetRotationKeyframes() => Rotation;
    /// <summary>vt+0x6C = 00917300(out): the frame keys.</summary>
    public EnbParticleProperty<float> GetFrameKeyframes() => Frame;
    /// <summary>vt+0x70 = 009173A0(out): the blur time keys.</summary>
    public EnbParticleProperty<float> GetBlurTimeKeyframes() => BlurTime;

    /// <summary>vt+0x74 = 00914560: FLD +0x2A8 (returned on the x87 stack, so a signalling NaN comes back quiet).</summary>
    public float GetOrientationRandom() => BitConverter.Int32BitsToSingle(EnbX87.FldFstp(BitConverter.SingleToInt32Bits(OrientationRandom)));

    /// <summary>vt+0x78 = 00916AB0(&amp;keys): the colour keys (values 0xC bytes each).</summary>
    public void SetColorKeyframes(EnbParticleProperty<Vector3> keys) => CopyIn(Color, keys);
    /// <summary>vt+0x7C = 00916BD0(&amp;keys): the opacity keys.</summary>
    public void SetOpacityKeyframes(EnbParticleProperty<float> keys) => CopyIn(Opacity, keys);
    /// <summary>vt+0x80 = 00916CB0(&amp;keys): the size keys.</summary>
    public void SetSizeKeyframes(EnbParticleProperty<float> keys) => CopyIn(Size, keys);

    /// <summary>vt+0x84 = 00916D90(&amp;keys, orientationRandom): the rotation keys, then +0x2A8 = the second argument
    /// (a dword copy).</summary>
    public void SetRotationKeyframes(EnbParticleProperty<float> keys, float orientationRandom)
    {
        CopyIn(Rotation, keys);
        OrientationRandom = orientationRandom;
    }

    /// <summary>vt+0x88 = 00916E90(&amp;keys): the frame keys.</summary>
    public void SetFrameKeyframes(EnbParticleProperty<float> keys) => CopyIn(Frame, keys);
    /// <summary>vt+0x8C = 00916F70(&amp;keys): the blur time keys.</summary>
    public void SetBlurTimeKeyframes(EnbParticleProperty<float> keys) => CopyIn(BlurTime, keys);

    /// <summary>vt+0x94 = 00914570: +0xC.</summary>
    public void SetValue0C(uint v) => SetU32(0xC, v);
    /// <summary>vt+0x98 = 009146A0(mode): +0x208 = (+0x208 &amp; 0xFFFFFF) | mode &lt;&lt; 24.</summary>
    public void SetLineMappingMode(int mode) => SetU32(0x208, (LineFlags & 0xFFFFFF) | ((uint)mode << 24));
    /// <summary>vt+0x9C = 00914580: +0x208 bit 0 (merge intersections) set when the argument is not 0, else cleared.</summary>
    public void SetMergeIntersections(int on) => SetLineBit(1, on);
    /// <summary>vt+0xA0 = 009145B0: bit 1 (freeze random).</summary>
    public void SetFreezeRandom(int on) => SetLineBit(2, on);
    /// <summary>vt+0xA4 = 009145E0: bit 2 (the segment renderer's sorting bit).</summary>
    public void SetLineBit2(int on) => SetLineBit(4, on);
    /// <summary>vt+0xA8 = 00914610: bit 3.</summary>
    public void SetLineBit3(int on) => SetLineBit(8, on);

    private void SetLineBit(uint bit, int on) => SetU32(0x208, on != 0 ? LineFlags | bit : LineFlags & ~bit);

    /// <summary>vt+0xAC = 00914640: +0x20C.</summary>
    public void SetLineSubdivisionLevel(uint v) => SetU32(0x20C, v);
    /// <summary>vt+0xB0 = 00914650: +0x210.</summary>
    public void SetLineNoiseAmplitude(float v) => SetF32(0x210, v);
    /// <summary>vt+0xB4 = 00914660: +0x214.</summary>
    public void SetLineMergeAbortFactor(float v) => SetF32(0x214, v);
    /// <summary>vt+0xB8 = 00914670: +0x218.</summary>
    public void SetLineTextureTileFactor(float v) => SetF32(0x218, v);
    /// <summary>vt+0xBC = 00914680(&amp;uv): +0x21C / +0x220.</summary>
    public void SetLineUVOffsetRate(float u, float v) { SetF32(0x21C, u); SetF32(0x220, v); }

    /// <summary>1 / 255 (DAT_00AE8BB4, 0.003921569f): a colour byte through FILD times this, stored as a float.</summary>
    public const float ByteToUnit = 0.003921569f;

    private static float Bits(int v) => BitConverter.Int32BitsToSingle(v);
    private static int I32(ReadOnlySpan<byte> b, int o) => BinaryPrimitives.ReadInt32LittleEndian(b[o..]);

    /// <summary>vt+4 = Load 00914FB0(loader): result 2; vt+0x130 (009150C0); then vt+0xC0 (0x501), vt+0xC4 (0x502) and
    /// vt+0xC8 (0x503) each returning 0, and by the version +0x10: not above 0x10000 vt+0x134 (00915160) and 0, else
    /// vt+0xCC (0x504) and vt+0xD0 (0x505) both 0 give 0. Then OpenChunk is called while the result is 0 (once more
    /// when it is not: that chunk stays open, as retail): 0x509..0x50D to vt+0xD4..vt+0xE4 (their result is the
    /// result), any other id skipped; CloseChunk; the next OpenChunk.</summary>
    public int Load(EnbChunkLoadClass loader)
    {
        int result = 2;
        ResetForLoad();
        if (LoadHeader(loader) == 0 && LoadUserData(loader) == 0 && LoadInfo(loader) == 0)
        {
            if (GetU32(0x10) < 0x10001)
            {
                ConvertOldInfo();
                result = 0;
            }
            else if (LoadInfoV2(loader) == 0 && LoadProps(loader) == 0)
            {
                result = 0;
            }
        }
        while (loader.OpenChunk() && result == 0)
        {
            switch (loader.CurChunkId())
            {
                case 0x509: result = LoadLineProperties(loader); break;
                case 0x50A: result = LoadRotationKeyframes(loader); break;
                case 0x50B: result = LoadFrameKeyframes(loader); break;
                case 0x50C: result = LoadBlurTimeKeyframes(loader); break;
                case 0x50D: result = LoadExtraInfo(loader); break;
            }
            loader.CloseChunk();
        }
        return result;
    }

    /// <summary>vt+0x130 = 009150C0: +0x18 (0x53 dwords), +0x164 (0x1F) and +0x1E0 (10) zeroed; +0x164 = 1, +0x1A8 =
    /// +0x1AC = 0; the shader DAT_00C010F8 (0x94033) unpacked into +0x1B0 (009958B0); the volume entries +0x168..+0x174
    /// and +0x188..+0x194 zeroed; vt+0x13C.</summary>
    public void ResetForLoad()
    {
        Data.AsSpan(0x18, 0x14C).Clear();
        Data.AsSpan(0x164, 0x7C).Clear();
        Data.AsSpan(0x1E0, 0x28).Clear();
        SetU32(0x164, 1);
        SetU32(0x1A8, 0);
        SetU32(0x1AC, 0);
        ShaderToStruct(EnbPointGroupClass.PresetShaderC010F8, Data.AsSpan(0x1B0, 0x10));
        Data.AsSpan(0x168, 0x10).Clear();
        Data.AsSpan(0x188, 0x10).Clear();
        FreeKeys();
    }

    /// <summary>vt+0xC0 = 00915460: OpenChunk; id 0x501: 0x14 bytes (zeroed first): +0 the version to +0x10, +4..+0x13 the
    /// name strdup'd to +4 (the old one is not freed); 0 on a full read; CloseChunk. Another id returns 2 with the chunk left
    /// open (as retail). A name without a NUL in its 16 bytes is taken whole: strdup reads on past auStack_10 into the frame,
    /// whose next byte is taken as 0 (nothing in the call wrote it).</summary>
    public int LoadHeader(EnbChunkLoadClass loader)
    {
        int result = 2;
        if (!loader.OpenChunk()) return result;
        if (loader.CurChunkId() != 0x501) return result;
        Span<byte> b = stackalloc byte[0x14];
        if (loader.Read(b) == 0x14)
        {
            int n = b[4..].IndexOf((byte)0);
            if (n < 0) n = 16; // the byte past auStack_10: 0
            Name = System.Text.Encoding.Latin1.GetString(b.Slice(4, n));
            SetI32(0x10, I32(b, 0));
            result = 0;
        }
        loader.CloseChunk();
        return result;
    }

    /// <summary>vt+0xC4 = 009154F0: OpenChunk; id 0x502: 0xC bytes (zeroed first): +0 to +0xC, +4 the text length; a length not 0:
    /// malloc(length + 1) to +8 with its first byte 0, then length bytes read into it (short: 2); 0 on the full reads; CloseChunk.
    /// Another id returns 2 with the chunk open. The text is up to its NUL; text without a NUL is taken whole (the malloc'd byte past
    /// the read, never written in the call, is taken as 0).</summary>
    public int LoadUserData(EnbChunkLoadClass loader)
    {
        int result = 2;
        if (!loader.OpenChunk()) return result;
        if (loader.CurChunkId() != 0x502) return result;
        Span<byte> b = stackalloc byte[0xC];
        if (loader.Read(b) == 0xC)
        {
            result = 0;
            SetI32(0xC, I32(b, 0));
            int length = I32(b, 4);
            if (!loader.CanHold(length)) // not in retail
            {
                result = 2;
                UserString = "";
            }
            else if (length != 0)
            {
                var text = new byte[length];
                if (loader.Read(text) != length)
                {
                    result = 2;
                    UserString = "";
                }
                else
                {
                    int n = Array.IndexOf(text, (byte)0);
                    if (n < 0) n = length; // the byte at [length] of the malloc'd text: 0
                    UserString = System.Text.Encoding.Latin1.GetString(text, 0, n);
                }
            }
        }
        loader.CloseChunk();
        return result;
    }

    /// <summary>vt+0xC8 = 00915590: OpenChunk; id 0x503: +0x18 (0x53 dwords) zeroed and 0x14C bytes read into it (0
    /// on a full read); CloseChunk. Another id returns 2 with the chunk open. The rate is looked at (<see cref="CheckRate"/>).</summary>
    public int LoadInfo(EnbChunkLoadClass loader)
    {
        if (!loader.OpenChunk()) return 2;
        if (loader.CurChunkId() != 0x503) return 2;
        Data.AsSpan(0x18, 0x14C).Clear();
        int result = loader.Read(Data.AsSpan(0x18, 0x14C)) == 0x14C ? 0 : 2;
        if (result == 0) CheckRate(loader);
        loader.CloseChunk();
        return result;
    }

    /// <summary>vt+0xCC = 00915780: OpenChunk; id 0x504: +0x164 (0x1F dwords) zeroed and 0x7C bytes read into it; on a
    /// full read 0, the randomizers +0x2D4 / +0x2D8 deleted through vt+0 (1) and rebuilt by vt+0x128 (009155F0) from
    /// the entries +0x168 / +0x188; CloseChunk. Another id returns 2 with the chunk open.</summary>
    public int LoadInfoV2(EnbChunkLoadClass loader)
    {
        if (!loader.OpenChunk()) return 2;
        if (loader.CurChunkId() != 0x504) return 2;
        int result = 2;
        Data.AsSpan(0x164, 0x7C).Clear();
        if (loader.Read(Data.AsSpan(0x164, 0x7C)) == 0x7C)
        {
            result = 0;
            DeleteRandomizers();
            CreationVolume = RandomizerFromEntry(0x168);
            VelocityRandomizer = RandomizerFromEntry(0x188);
            if (CreationVolume is null || VelocityRandomizer is null) // a kind there is not: the emitter 0097D910 asks it without a test; not in retail
            {
                loader.Report("no such kind of volume");
                result = 2;
            }
        }
        loader.CloseChunk();
        return result;
    }

    private void DeleteRandomizers()
    {
        if (CreationVolume is not null)
        {
            CreationVolume.ScalarDeletingDestructor(1);
            CreationVolume = null;
        }
        if (VelocityRandomizer is not null)
        {
            VelocityRandomizer.ScalarDeletingDestructor(1);
            VelocityRandomizer = null;
        }
    }

    /// <summary>vt+0xD0 = 00915840: vt+0x13C; OpenChunk and id 0x505, else 2 (the chunk left open). The 0x28-byte header (zeroed
    /// first; short: 2 after CloseChunk): the colour / opacity / size key counts minus 1 to +0x260 / +0x274 / +0x288; the colour
    /// random bytes (+0xC..+0xE) FILD * 1/255 to +0x254 / +0x258 / +0x25C; the opacity and size randoms (+0x10 / +0x14) by MOV to
    /// +0x270 / +0x284. Arrays for counts not 0 (times 4 bytes, values 0xC or 4). vt+0xE8 (00915BC0) reads the first colour key into
    /// +0x248 (its time dropped), then one per key; when count - 1 &gt; 0 (signed) and the last value is (0, 0, 0) (FCOMP, C3: equal
    /// or unordered) and a random component is above 0 (TEST AH,0x41), the last value becomes the negated random (FLD / FCHS / FSTP).
    /// The same with vt+0xEC (00915C70) for opacity (+0x26C) and vt+0xF0 (00915CD0) for size (+0x280). 0; CloseChunk. A key read that
    /// fails writes nothing: the allocated slot keeps what it held (0 here) and the loop goes on.</summary>
    public int LoadProps(EnbChunkLoadClass loader)
    {
        FreeKeys();
        if (!loader.OpenChunk() || loader.CurChunkId() != 0x505) return 2;
        int result = 2;
        Span<byte> h = stackalloc byte[0x28];
        h.Clear();
        if (loader.Read(h) == 0x28 && HoldsKeys(loader, I32(h, 0)) && HoldsKeys(loader, I32(h, 4)) && HoldsKeys(loader, I32(h, 8)))
        {
            Color.NumKeyFrames = (uint)(I32(h, 0) - 1);
            Opacity.NumKeyFrames = (uint)(I32(h, 4) - 1);
            Size.NumKeyFrames = (uint)(I32(h, 8) - 1);
            Color.Rand = new Vector3(h[0xC] * ByteToUnit, h[0xD] * ByteToUnit, h[0xE] * ByteToUnit);
            Opacity.Rand = Bits(I32(h, 0x10));
            Size.Rand = Bits(I32(h, 0x14));
            if (Color.NumKeyFrames != 0) { Color.KeyTimes = new float[Color.NumKeyFrames]; Color.Values = new Vector3[Color.NumKeyFrames]; }
            if (Opacity.NumKeyFrames != 0) { Opacity.KeyTimes = new float[Opacity.NumKeyFrames]; Opacity.Values = new float[Opacity.NumKeyFrames]; }
            if (Size.NumKeyFrames != 0) { Size.KeyTimes = new float[Size.NumKeyFrames]; Size.Values = new float[Size.NumKeyFrames]; }

            ReadColorKey(loader, out _, out var c0);
            Color.Start = c0 ?? Color.Start;
            for (uint i = 0; i < Color.NumKeyFrames; i++)
            {
                if (!ReadColorKey(loader, out var t, out var v)) continue; // nothing written: the slot keeps 0
                Color.KeyTimes![i] = t!.Value;
                Color.Values![i] = v!.Value;
            }
            int last = (int)Color.NumKeyFrames - 1;
            if (last > 0)
            {
                var v = Color.Values![last];
                if (ZeroOrUnordered(v.X) && ZeroOrUnordered(v.Y) && ZeroOrUnordered(v.Z)
                    && (Color.Rand.X > 0f || Color.Rand.Y > 0f || Color.Rand.Z > 0f))
                    Color.Values[last] = new Vector3(-Color.Rand.X, -Color.Rand.Y, -Color.Rand.Z);
            }

            ReadScalarKey(loader, out _, out var o0);
            Opacity.Start = o0 ?? Opacity.Start;
            for (uint i = 0; i < Opacity.NumKeyFrames; i++)
            {
                if (!ReadScalarKey(loader, out var t, out var v)) continue; // nothing written: the slot keeps 0
                Opacity.KeyTimes![i] = t!.Value;
                Opacity.Values![i] = v!.Value;
            }
            ReadScalarKey(loader, out _, out var s0);
            Size.Start = s0 ?? Size.Start;
            for (uint i = 0; i < Size.NumKeyFrames; i++)
            {
                if (!ReadScalarKey(loader, out var t, out var v)) continue; // nothing written: the slot keeps 0
                Size.KeyTimes![i] = t!.Value;
                Size.Values![i] = v!.Value;
            }
            result = 0;
        }
        loader.CloseChunk();
        return result;
    }

    // A 0505 count has the start value in it: 1 at least. A count of 0 makes retail ask for 4 GB. Not in retail.
    private static bool HoldsKeys(EnbChunkLoadClass loader, int count) => loader.CanHold(count == 0 ? -1 : count, 8);

    private static bool ZeroOrUnordered(float v) => v == 0f || float.IsNaN(v);

    /// <summary>vt+0xE8 = 00915BC0(loader, &amp;time, &amp;colour): 8 bytes (zeroed first); short: false and nothing
    /// written; else the time dword, and the colour bytes +4 / +5 / +6 each FILD * 1/255 (DAT_00AE8BB4) to [0] / [1] /
    /// [2]; true.</summary>
    public static bool ReadColorKey(EnbChunkLoadClass loader, out float? time, out Vector3? colour)
    {
        Span<byte> b = stackalloc byte[8];
        b.Clear();
        time = null;
        colour = null;
        if (loader.Read(b) != 8) return false;
        time = Bits(I32(b, 0));
        colour = new Vector3(b[4] * ByteToUnit, b[5] * ByteToUnit, b[6] * ByteToUnit);
        return true;
    }

    /// <summary>vt+0xEC = 00915C70 and vt+0xF0 = 00915CD0 (the same body): 8 bytes; short: false; else the time and
    /// the value dwords; true.</summary>
    public static bool ReadScalarKey(EnbChunkLoadClass loader, out float? time, out float? value)
    {
        Span<byte> b = stackalloc byte[8];
        time = null;
        value = null;
        if (loader.Read(b) != 8) return false;
        time = Bits(I32(b, 0));
        value = Bits(I32(b, 4));
        return true;
    }

    /// <summary>vt+0xD4 = 00915D30: id 0x509 and 0x40 bytes read into +0x208 give 0, else 2.</summary>
    public int LoadLineProperties(EnbChunkLoadClass loader) =>
        loader.CurChunkId() == 0x509 && loader.Read(Data.AsSpan(0x208, 0x40)) == 0x40 ? 0 : 2;

    // The 0x50A..0x50C readers keep their stack slots across the loop: a slot read before any read filled it holds 0 here
    // (nothing in the call wrote it); a short read leaves what it wrote and the rest as it was.

    /// <summary>vt+0xD8 = 00915D80: 0x10 bytes (short: 2, the slots as the read left them, else 0): the count to +0x29C, +4 to +0x298
    /// (random), +8 to +0x2A8 (orientation random); 8 bytes whose second dword (on a full read) goes to +0x294 (start);
    /// arrays for a count not 0; per key while the result is 0: 8 bytes to the time and value, short: 2 and both 0.</summary>
    public int LoadRotationKeyframes(EnbChunkLoadClass loader)
    {
        int result = 0;
        Span<byte> h = stackalloc byte[0x10];
        h.Clear(); // uStack_10..uStack_8: 0 where no read wrote them
        if (loader.Read(h) != 0x10) result = 2;
        Rotation.Rand = Bits(I32(h, 4));
        OrientationRandom = Bits(I32(h, 8));
        Span<byte> k = stackalloc byte[8];
        if (loader.Read(k) == 8) Rotation.Start = Bits(I32(k, 4));
        if (!loader.CanHold(I32(h, 0), 8)) return 2; // no keys; not in retail
        Rotation.NumKeyFrames = (uint)I32(h, 0);
        if (Rotation.NumKeyFrames != 0) { Rotation.KeyTimes = new float[Rotation.NumKeyFrames]; Rotation.Values = new float[Rotation.NumKeyFrames]; }
        for (uint i = 0; i < Rotation.NumKeyFrames; i++)
        {
            if (result != 0) return result;
            if (loader.Read(k) == 8)
            {
                Rotation.KeyTimes![i] = Bits(I32(k, 0));
                Rotation.Values![i] = Bits(I32(k, 4));
            }
            else
            {
                result = 2;
                Rotation.KeyTimes![i] = 0f;
                Rotation.Values![i] = 0f;
            }
        }
        return result;
    }

    /// <summary>vt+0xDC = 00915E90: 0x10 bytes (short: 2); 8 bytes whose second dword goes to +0x2AC (start); the count
    /// to +0x2B4 and +4 to +0x2B0 (random); arrays; per key while the result is 0: 8 bytes (short: 2) and the slots
    /// (uStack_20 / uStack_1c: what the last read of the call left, else 0) stored as the time and value.</summary>
    public int LoadFrameKeyframes(EnbChunkLoadClass loader) =>
        LoadScalarKeys(loader, 0x10, Frame, "00915E90");

    /// <summary>vt+0xE0 = 00915F70: as 00915E90 with a 0xC-byte header, the blur time keys (+0x2C0..+0x2D0).</summary>
    public int LoadBlurTimeKeyframes(EnbChunkLoadClass loader) =>
        LoadScalarKeys(loader, 0xC, BlurTime, "00915F70");

    private static int LoadScalarKeys(EnbChunkLoadClass loader, int headerSize, EnbParticleProperty<float> p, string where)
    {
        int result = 0;
        Span<byte> h = stackalloc byte[headerSize];
        h.Clear(); // the header slots: 0 where no read wrote them
        if (loader.Read(h) != headerSize) result = 2;
        Span<byte> k = stackalloc byte[8];
        if (loader.Read(k) == 8) p.Start = Bits(I32(k, 4));
        p.Rand = Bits(I32(h, 4));
        if (!loader.CanHold(I32(h, 0), 8)) return 2; // no keys; not in retail
        p.NumKeyFrames = (uint)I32(h, 0);
        if (p.NumKeyFrames != 0) { p.KeyTimes = new float[p.NumKeyFrames]; p.Values = new float[p.NumKeyFrames]; }
        Span<byte> key = stackalloc byte[8]; // uStack_20 / uStack_1c: kept across the keys, 0 before any read wrote them
        key.Clear();
        for (uint i = 0; i < p.NumKeyFrames; i++)
        {
            if (result != 0) return result;
            if (loader.Read(key) != 8) result = 2;
            p.KeyTimes![i] = Bits(I32(key, 0));
            p.Values![i] = Bits(I32(key, 4));
        }
        return result;
    }

    /// <summary>vt+0xE4 = 00916050: +0x1E0 (10 dwords) zeroed and 0x28 bytes read into it: 0 on a full read, else 2.</summary>
    public int LoadExtraInfo(EnbChunkLoadClass loader)
    {
        Data.AsSpan(0x1E0, 0x28).Clear();
        return loader.Read(Data.AsSpan(0x1E0, 0x28)) == 0x28 ? 0 : 2;
    }

    /// <summary>vt+0x134 = 00915160, only for a version below 0x20000: +0x164 = 1, +0x1A8 = +0x1AC = 0; the shader
    /// DAT_00C010F8 (0x94033), or DAT_00C01174 (0x980B3) when the asset manager's Get_Texture (vt+0x30)(+0x18, 0, 0, 1)
    /// gives a texture whose format (+0x54) is 2, 6, 7, 9, 10, 12, 15, 16 or 21..24 (the texture released), unpacked into
    /// +0x1B0; the creation entry (kind 0, a box) +0x16C..+0x174 = +0x134 * 0.001f (00AEDC40; FLD / FMUL / FSTP, the
    /// second product FST and FSTP), the velocity entry (kind 0) +0x18C..+0x194 = the dword +0x130; the randomizers
    /// deleted and rebuilt from the entries (vt+0x128); vt+0x13C; the colour start = the start colour bytes
    /// +0x15C..+0x15E * 1/255, random 0, one key at +0x138 (the fade time) with the end colour bytes +0x160..+0x162; the
    /// opacity start = +0x15F * 1/255, random 0, one key at +0x138 with +0x163 * 1/255; the size start = +0x11C, random
    /// 0, no keys.</summary>
    public void ConvertOldInfo()
    {
        if (GetU32(0x10) >= 0x20000) return;
        SetU32(0x164, 1);
        SetU32(0x1A8, 0);
        SetU32(0x1AC, 0);
        uint shader = EnbPointGroupClass.PresetShaderC010F8;
        var texture = EnbW3DAssetManager.Instance!
            .GetTexture(TextureFilename, 0, 0, true);
        if (texture is not null)
        {
            if (texture.Format is 2 or 6 or 7 or 9 or 10 or 12 or 15 or 16 or (>= 21 and <= 24)) shader = 0x980B3;
            texture.ReleaseRef();
        }
        ShaderToStruct(shader, Data.AsSpan(0x1B0, 0x10));
        int velocityRandom = GetI32(0x130);
        SetI32(0x188, 0);
        SetI32(0x194, velocityRandom);
        float position = GetF32(0x134) * 0.001f;
        SetI32(0x168, 0);
        SetI32(0x18C, velocityRandom);
        SetF32(0x16C, position);
        position = GetF32(0x134) * 0.001f;
        SetI32(0x190, velocityRandom);
        SetF32(0x170, position);
        SetF32(0x174, position);
        DeleteRandomizers();
        CreationVolume = RandomizerFromEntry(0x168);
        VelocityRandomizer = RandomizerFromEntry(0x188);
        FreeKeys();
        Color.Start = new Vector3(Data[0x15C] * ByteToUnit, Data[0x15D] * ByteToUnit, Data[0x15E] * ByteToUnit);
        Color.Rand = Vector3.Zero;
        Color.NumKeyFrames = 1;
        Color.KeyTimes = new[] { GetF32(0x138) };
        Color.Values = new[] { new Vector3(Data[0x160] * ByteToUnit, Data[0x161] * ByteToUnit, Data[0x162] * ByteToUnit) };
        Opacity.Rand = 0f;
        Opacity.NumKeyFrames = 1;
        Opacity.Start = Data[0x15F] * ByteToUnit;
        Opacity.KeyTimes = new[] { GetF32(0x138) };
        Opacity.Values = new[] { Data[0x163] * ByteToUnit };
        Size.Rand = 0f;
        Size.NumKeyFrames = 0;
        Size.Start = GetF32(0x11C);
    }
}
