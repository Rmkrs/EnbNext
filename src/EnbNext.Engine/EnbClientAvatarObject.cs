using System.Buffers.Binary;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>A retail std::list sentinel as the avatar object's ctor builds it: a 0xC node (AllocateMemory 0xC) whose +0
/// (next) and +4 (prev) point at itself, +8 the value; the list's +0 the allocator byte, +4 the sentinel, +8 the size.</summary>
public sealed class EnbAvatarListNode<T>
{
    public EnbAvatarListNode<T>? Next;
    public EnbAvatarListNode<T>? Prev;
    public T? Value;
}

/// <summary>The avatar object 0077B870 (900 bytes; vtables 00B044D0 / +8 00B044B8 / +0x10 00B044B4) over the composite
/// base 00985DF0 (<see cref="EnbCompositeRenderObjClass"/>). Its vtable 00B044D0: vt+4 the scalar deleting destructor
/// 0077C050, vt+8 Clone 0077C870 (a new 900-byte object, copy 0077C8F0), vt+0xC Class_ID 004628B0 (-1). The fields are
/// named by their retail offset; +0xF8 the AvatarData (0x10C, <see cref="AvatarData"/>).</summary>
public partial class EnbClientAvatarObject : EnbCompositeRenderObjClass
{
    /// <summary>+0xBC: the 0x70 morph animation 00986F10 that 0077DA20 builds from the three HSKEL / HANIM poses.</summary>
    public EnbHMorphAnimClass? FBC;
    /// <summary>+0xC0 / +0xC4: ConstructFixedStrideArray(+0xC0, 4, 2, 004139F8 -> 0078A440: *p = 0), two reference
    /// pointers: the body animations 007831C0 loads (Get_HAnim; +0xC4 the one whose frame rate sets +0x218).</summary>
    public readonly EnbHAnimClass?[] FC0 = new EnbHAnimClass?[2];
    /// <summary>+0xC8 / +0xC9</summary>
    public readonly byte[] FC8 = new byte[2];
    /// <summary>+0xCC / +0xD0: each slot's frame (floats, 00783620).</summary>
    public readonly float[] FCC = new float[2];
    /// <summary>+0xD4 / +0xD8: each slot's target frame or the factor of its last frame (floats, 00783620).</summary>
    public readonly float[] FD4 = new float[2];
    /// <summary>+0xDC / +0xE0: each slot's flags (-1 none; 1 an absolute target, 2 not marked done, 4 snapped to the
    /// target).</summary>
    public readonly int[] FDC = new int[2];
    public int FE4;
    /// <summary>+0xE8..+0xF3: the chat edit stream 004C4430 (vtable 00AEBAA8; +0xEC its bytes, +0xF0 their size).</summary>
    public readonly EnbChatEditStream FE8;
    /// <summary>+0xF4: the NLP object (0x14, 0078EB50).</summary>
    public EnbPlayerNlp? Nlp;
    /// <summary>+0xF8: AvatarData_CopyCtor of the ctor's data.</summary>
    public readonly EnbClientAvatarData AvatarData;

    public int F204, F208, F20C, F210;
    public byte F214, F215;
    /// <summary>+0x218 / +0x21C: 007831C0's time of the second animation (0.5f capped by frames / rate) or 0.</summary>
    public float F218, F21C;
    public byte F220, F221;
    public int F224;
    /// <summary>+0x228: the blend clock 00783B50 steps by dt (twentieths of a second carried).</summary>
    public float F228;
    /// <summary>+0x22C: the idle time 00781EA0 compares with the fidget delay + +0x224 (a float; 0 after a bored pick).</summary>
    public float F22C;
    public byte F230, F231, F232, F233;
    /// <summary>+0x234: the K_HEAD bone's height above skel_reference (+0x2C of each bone transform), 0077E9D0.</summary>
    public float F234;
    public int F238, F23C, F240, F244, F248, F24C;
    /// <summary>+0x250..+0x268: the head noise 007854B0 steps (floats): +0x250 / +0x258 the bias, +0x254 / +0x25C the
    /// pitch / yaw in degrees, +0x260 the time carried (twentieths of a second), +0x264 / +0x268 the random pull.</summary>
    public float F250, F254, F258, F25C, F260, F264, F268;
    /// <summary>+0x26C / +0x270: the head-noise tick count and the tick of the next random pull.</summary>
    public int F26C, F270;
    /// <summary>+0x274..+0x287: the AvatarData's body weights (+0x1A4) as the ctor copies them.</summary>
    public readonly float[] F274 = new float[5];
    /// <summary>+0x288..+0x29B: the head weights (+0x1B8) as the ctor copies them.</summary>
    public readonly float[] F288 = new float[5];
    public byte F29C, F29D;
    public byte F2A0;
    /// <summary>+0x2A4..+0x2AC: a std::vector of queued line pointers (begin, end, storage end; +0x2A0 its allocator
    /// byte), empty from the ctor; 00781880 appends, 00782200 takes the first.</summary>
    public EnbStdVector<EnbAvatarQueuedLine?> F2A4;
    /// <summary>+0x2B0: the model whose HAIR / EAR / GOGGLE / BEARD sub-objects 0077D4A0 removes.</summary>
    public EnbRenderObjClass? F2B0;
    /// <summary>+0x2B4: the body asset 0077E9D0 creates ("%s%sBODY%02d%02d" / "ANPCBODY%03d").</summary>
    public EnbRenderObjClass? F2B4;
    /// <summary>+0x2B8: the object 0077E9D0 puts on K_HEAD; +0x2BC: the body model (the clone of +0x2B4); +0x2C0: the
    /// "avcollision" object on skel_reference; +0x2C4: a second skel_reference object.</summary>
    public EnbRenderObjClass? F2B8, F2BC, F2C0, F2C4;
    /// <summary>+0x2C8 / +0x2CC / +0x2D0 / +0x2D4: the hair, ear, goggle and beard parts (each the clone 0077F960 keeps).</summary>
    public EnbRenderObjClass? F2C8, F2CC, F2D0, F2D4;
    /// <summary>+0x2D8 / +0x2DC / +0x2E0: the weapon objects (WEAPON01 or WEAPON04 / WEAPON02 / WEAPON03); +0x2E4: the
    /// hmask head mask on K_HEAD.</summary>
    public EnbRenderObjClass? F2D8, F2DC, F2E0, F2E4;
    /// <summary>+0x2E8: the sound object (LoadAudioResource 0043ED30, the +0x10 part referenced) 00784E31 / 007861F7 (007861B0) keep; 00781EA0
    /// and 007861B0 call its vt+0xA0(1) and release it.</summary>
    public IEnbRslSound? F2E8;
    /// <summary>+0x2EC: the name 00783B50 hands 006ACF50 when +0x2F0 runs out; +0x2F0 that countdown (60 seconds).</summary>
    public string? F2EC;
    public float F2F0;
    public byte F2F4, F2F5;
    public int F2F8;
    public float F2FC, F300, F304;
    public float F308, F30C, F310;
    /// <summary>+0x314: the breathe number 00781EA0 picked last (1 after "breathe1").</summary>
    public int F314;
    /// <summary>+0x330..+0x35F: twelve floats, built as the identity 3x4.</summary>
    public readonly float[] F330 = new float[12];
    /// <summary>+0x360..+0x368: the step 00783B50 adds to the +0x330 translation.</summary>
    public float F360, F364, F368;
    public byte F36C;
    /// <summary>+0x370 / +0x374: reference-counted objects (+4 the count; the copy 0077C8F0 references them), 0 from the
    /// ctor.</summary>
    public EnbRefCountClass? F370, F374;
    public float F378;
    /// <summary>+0x37C: the countdown 007897D0 runs down by the frame time; +0x380 its swap mode (2 / 4 show).</summary>
    public float F37C;
    public int F380;

    /// <summary>0077B870(data, param_2, param_3, param_4) (thunk in CreateAndCacheAvatar 0074C3B0), in the asm order:
    /// the base 00985DF0; +0xBC = 0; the two-slot array; +0xE4 = 0; 004C4430 at +0xE8; +0xF4 = 0; AvatarData_CopyCtor at
    /// +0xF8; the defaults +0x204..+0x380 (+0x2A0 / +0x318 / +0x324 = param_2, the two list sentinels allocated
    /// self-linked, +0x2FC..+0x304 = 1.0, +0x330 the identity, +0x378 = -100.0); the vtables; the two-slot reset (each
    /// slot's reference released and nulled, +0xC8[i] = 0, +0xCC[i] = 0, +0xD4[i] = 0, +0xDC[i] = -1); +0x274.. /
    /// +0x288.. copied from +0x1A4.. / +0x1B8.. 004C2BB0(+0xF8). param_2 == 0: +0x221 = 0; else the NLP, the model, the
    /// weights, 00781EA0, 00780810(param_4) (<see cref="ApplyShipColours"/>) and +0x221 = 1. Then 0077D4A0 when param_3
    /// == 0 or the AvatarData's +8 (+0x100) is not 0. param_4 is only handed to 00780810: the sclient's environment map
    /// manager +0x1338 there (0053B7A0's call); every 0077B870 caller passes 0.</summary>
    public EnbClientAvatarObject(EnbClientAvatarData data, byte param2, byte param3, EnbEnvironmentMap? param4)
    {
        try
        {
            FBC = null;
            FE4 = 0;
            FE8 = new EnbChatEditStream();
            Nlp = null;
            AvatarData = EnbClientAvatarData.Copy(data);
            F204 = 0; F208 = 0; F20C = 2; F210 = 0;
            F214 = 0; F215 = 0;
            F218 = 0; F21C = 0;
            F220 = 0; F221 = 0;
            F224 = 0; F228 = 0; F22C = 0;
            F230 = 1; F231 = 0; F232 = 0; F233 = 1;
            F234 = 0f; F238 = 0; F23C = 0; F240 = 0; F244 = 0; F248 = 0; F24C = -1; F250 = 0;
            F254 = 0; F258 = 0; F25C = 0; F260 = 0; F264 = 0; F268 = 0; F26C = 0; F270 = 0;
            F29C = 0; F29D = 0;
            F2A0 = param2;
            F2A4 = new EnbStdVector<EnbAvatarQueuedLine?>(); F2B0 = null; F2B4 = null; F2B8 = null; F2BC = null; F2C0 = null; F2C4 = null;
            F2C8 = null; F2CC = null; F2D0 = null; F2D4 = null;
            F2D8 = null; F2DC = null; F2E0 = null; F2E4 = null; F2E8 = null; F2EC = null; F2F0 = 0;
            F2F4 = 1; F2F5 = 1;
            F2F8 = 0;
            F2FC = 1f; F300 = 1f; F304 = 1f;
            F308 = 0f; F30C = 0f; F310 = 0f; F314 = 0;
            Way318.Construct();
            Way324.Construct();
            F330[0] = 1f; F330[5] = 1f; F330[10] = 1f;
            F360 = 0; F364 = 0; F368 = 0;
            F36C = 0;
            F370 = null; F374 = null;
            F378 = -100f;
            F37C = 0; F380 = 0;
            for (int i = 0; i < 2; i++)
            {
                if (FC0[i] is { } held) held.ReleaseRef();
                FC0[i] = null;
                FC8[i] = 0;
                FCC[i] = 0;
                FD4[i] = 0;
                FDC[i] = -1;
            }
            var bytes = AvatarData.Bytes;
            for (int i = 0; i < 5; i++)
                F274[i] = BinaryPrimitives.ReadSingleLittleEndian(bytes.AsSpan(0xAC + i * 4));
            for (int i = 0; i < 5; i++)
                F288[i] = BinaryPrimitives.ReadSingleLittleEndian(bytes.AsSpan(0xC0 + i * 4));
            AvatarData.ApplyCreationDefaults();
            if (param2 == 0)
                F221 = 0;
            else
            {
                BuildNlp();
                BuildModel();
                if (AvatarData.ReadInt32(8) == 0)
                {
                    F29C = 1;
                    NormaliseWeights(0x1A4 - 0xF8, 0x2D5);
                    F29D = 1;
                    NormaliseWeights(0x1B8 - 0xF8, 0x2EC);
                    BlendBodyWeights(1, 0);
                    BlendHeadWeights(1, 0);
                }
                PickIdleAnimation();
                ApplyShipColours(param4);
                F221 = 1;
            }
            if (param3 == 0 || AvatarData.ReadInt32(8) != 0)
                ReleaseParts();
        }
        catch
        {
            // Not in retail: nobody has the object yet, so it goes with what it has.
            if (HasNoWays) FreeFields();
            else ReleaseRef();
            throw;
        }
    }

    /// <summary>0077E610 (fastcall; x87 on 0077E610..0077E7B1), in the asm order: +0x221 set -> nothing. Else
    /// 00781680 and +0x224 = 009D0000(00BDBB84, 0, fidget delay / 2) (<see cref="BuildNlp"/>); 0077DA20 (<see
    /// cref="BuildModel"/>); the AvatarData's +8 (+0x100) 0: +0x29C = 1, the +0x1A4 weights normalised (line 0x2D5; sum
    /// = sum + w, then each w / sum when sum &gt; 0), +0x29D = 1, the +0x1B8 weights (line 0x2EC), 00781410(1, 0) and
    /// 00781570(1, 0); then 00781EA0, 0077D4A0 (<see cref="ReleaseParts"/>) and +0x221 = 1. Returns this.</summary>
    public EnbClientAvatarObject Initialize()
    {
        if (F221 == 0)
        {
            BuildNlp();
            BuildModel();
            if (AvatarData.ReadInt32(8) == 0)
            {
                F29C = 1;
                NormaliseWeights(0x1A4 - 0xF8, 0x2D5);
                F29D = 1;
                NormaliseWeights(0x1B8 - 0xF8, 0x2EC);
                BlendBodyWeights(1, 0);
                BlendHeadWeights(1, 0);
            }
            PickIdleAnimation();
            ReleaseParts();
            F221 = 1;
        }
        return this;
    }

    /// <summary>0077E3D0(this, value) (thiscall RET 4): +0x204 = value.</summary>
    public void SetF204(int value) => F204 = value;

    /// <summary>00780810(this, map) (thiscall RET 4), in the asm order. A null map: nothing. Else a stack std::vector
    /// (its allocator byte the map pointer's low byte, begin / end / storage end 0) gets the two 0x20-byte entries of
    /// <see cref="AddShipColourEntries"/>, then 0080FCE0(+0x2BC, entries, map, +0x158) and 0080FCE0(+0x2B8, ...) (<see
    /// cref="EnbShipUtils.ColorizeModel"/>; +0x158 is the AvatarData's +0x60), then the storage freed (FreeMemory of
    /// begin).</summary>
    public void ApplyShipColours(EnbEnvironmentMap? map)
    {
        if (map is null) return;
        // A std::vector on 00780810's stack, whose storage 0062A0A0 allocates; it always has these two.
        Span<EnbShipColorizationEntry> entries = stackalloc EnbShipColorizationEntry[2];
        AddShipColourEntries(entries);
        EnbShipUtils.ColorizeModel(F2BC, entries, map, AvatarData);
        EnbShipUtils.ColorizeModel(F2B8, entries, map, AvatarData);
    }

    /// <summary>00780810's two inserts (0078084F..007809D6), each 0062A0A0(end, 1, entry). The first entry: +0x194 with the colour +0x164 /
    /// +0x168 / +0x16C, then +0x198 with +0x170 / +0x174 / +0x178 (copied by 00780AC0); the second: +0x19C with +0x17C / +0x180 / +0x184,
    /// then +0x1A0 with +0x188 / +0x18C / +0x190. An index not below 0 (JL) takes 1.0f for its three colours. The first colour of each first
    /// half goes through the x87 (FLD float 00AE7240 = 1.0f or FLD +0x164 / +0x17C, FSTP float: a signalling NaN comes out quiet); the
    /// others are dword moves.</summary>
    public void AddShipColourEntries(Span<EnbShipColorizationEntry> entries)
    {
        entries[0] = ShipColourEntry(0x194, 0x164, 0x198, 0x170);
        entries[1] = ShipColourEntry(0x19C, 0x17C, 0x1A0, 0x188);
    }

    // The offsets are the object's; the AvatarData starts at +0xF8.
    private EnbShipColorizationEntry ShipColourEntry(int index0, int colour0, int index1, int colour1)
    {
        var e = new EnbShipColorizationEntry { Index0 = AvatarData.ReadInt32(index0 - 0xF8) };
        if (e.Index0 >= 0)
        {
            e.R0 = 1f; e.G0 = 1f; e.B0 = 1f;
        }
        else
        {
            e.R0 = X87LoadStore(AvatarData.ReadInt32(colour0 - 0xF8));
            e.G0 = BitConverter.Int32BitsToSingle(AvatarData.ReadInt32(colour0 + 4 - 0xF8));
            e.B0 = BitConverter.Int32BitsToSingle(AvatarData.ReadInt32(colour0 + 8 - 0xF8));
        }
        e.Index1 = AvatarData.ReadInt32(index1 - 0xF8);
        if (e.Index1 >= 0)
        {
            e.R1 = 1f; e.G1 = 1f; e.B1 = 1f;
        }
        else
        {
            e.R1 = BitConverter.Int32BitsToSingle(AvatarData.ReadInt32(colour1 - 0xF8));
            e.G1 = BitConverter.Int32BitsToSingle(AvatarData.ReadInt32(colour1 + 4 - 0xF8));
            e.B1 = BitConverter.Int32BitsToSingle(AvatarData.ReadInt32(colour1 + 8 - 0xF8));
        }
        return e;
    }

    // FLD float / FSTP float: every value comes back unchanged except a signalling NaN, which gets its quiet bit.
    private static float X87LoadStore(int bits)
    {
        if ((bits & 0x7F800000) == 0x7F800000 && (bits & 0x007FFFFF) != 0) bits |= 0x00400000;
        return BitConverter.Int32BitsToSingle(bits);
    }

    /// <summary>0077B870's weight normalisation (0077BC95 / 0077BD2D) over the AvatarData's five floats at the offset
    /// (+0x1A4 body, +0x1B8 head): each below 0.0f (FCOMP, TEST AH,1: unordered too) or above 1.0f (TEST AH,0x41) ->
    /// ReportAssertionFailure("weights[i]>=0.0f && weights[i]<=1.0f" 00B9CE34, 00B9CE74, line) and on; sum = sum + w in
    /// order; a sum above 0.0f (DAT_00AE7244) divides each in place.</summary>
    public void NormaliseWeights(int dataOffset, int line)
    {
        var bytes = AvatarData.Bytes;
        float sum = 0f;
        for (int i = 0; i < 5; i++)
        {
            float w = BinaryPrimitives.ReadSingleLittleEndian(bytes.AsSpan(dataOffset + i * 4));
            if (!(w >= 0f) || w > 1f) EnbRetailReport.ReportAssertionFailure(0x00B9CE34, 0x00B9CE74, line);
            sum = sum + w;
        }
        if (!(sum > 0f)) return;
        for (int i = 0; i < 5; i++)
        {
            var span = bytes.AsSpan(dataOffset + i * 4);
            BinaryPrimitives.WriteSingleLittleEndian(span, BinaryPrimitives.ReadSingleLittleEndian(span) / sum);
        }
    }

    /// <summary>The blend 00781410 / 00781570 share: f = 1.0f times 0.75f (DAT_00AFF7EC) per step, g = 1.0f - f; per weight
    /// i: immediate == 1, or |current - target| not at least 0.0001f (DAT_00AE7850, a double holding 0.0001f; FCOMP, TEST
    /// AH,1: unordered too) -> current = target; else current = g * target + f * current (FADDP) and changed. The target is
    /// the AvatarData's float at the offset.</summary>
    public bool BlendWeights(float[] current, int dataOffset, int immediate, int steps)
    {
        float f = 1f;
        for (int n = steps; n > 0; n--) f = f * 0.75f;
        float g = 1f - f;
        bool changed = false;
        for (int i = 0; i < 5; i++)
        {
            float target = BinaryPrimitives.ReadSingleLittleEndian(AvatarData.Bytes.AsSpan(dataOffset + i * 4));
            if (immediate == 1 || !(MathF.Abs(current[i] - target) >= 0.0001f))
                current[i] = target;
            else
            {
                changed = true;
                current[i] = g * target + f * current[i];
            }
        }
        return changed;
    }

    /// <summary>00781410(this, immediate, steps) (thiscall RET 8): +0x2BC null -> LogErrorMessage("Avatar Morphing" 00B9D100,
    /// 00BDA908, 00B9CE74, 0x5A3, "Missing main avatar body object" 00B9D23C), +0x29C = 0, +0x29D = 0. Else the body weights +0x274
    /// blended toward +0x1A4 (<see cref="BlendWeights"/>), none changed -> +0x29C = 0; 00780AF0 (thunk 00418A7A); +0x234 = +0x2BC
    /// vt+0xB8("K_HEAD")'s +0x2C - its vt+0xB8("skel_reference")'s +0x2C.</summary>
    public void BlendBodyWeights(int immediate, int steps)
    {
        if (F2BC is null)
        {
            EnbRetailReport.LogErrorMessage(0x00B9D100, 0x00BDA908, 0x00B9CE74, 0x5A3, 0x00B9D23C, 0);
            F29C = 0;
            F29D = 0;
            return;
        }
        if (!BlendWeights(F274, 0x1A4 - 0xF8, immediate, steps)) F29C = 0;
        ScaleBody();
        float head = F2BC.GetBoneTransform("K_HEAD").M34;
        F234 = head - F2BC.GetBoneTransform("skel_reference").M34;
    }

    /// <summary>00781570(this, immediate, steps) (thiscall RET 8): +0x2B8 null -> LogErrorMessage("Avatar Morphing",
    /// 0x5D2, "Missing main avatar head object" 00B9D264), +0x29D = 0. Else the head weights +0x288 blended toward +0x1B8,
    /// none changed -> +0x29D = 0; 00780F30.</summary>
    public void BlendHeadWeights(int immediate, int steps)
    {
        if (F2B8 is null)
        {
            EnbRetailReport.LogErrorMessage(0x00B9D100, 0x00BDA908, 0x00B9CE74, 0x5D2, 0x00B9D264, 0);
            F29D = 0;
            return;
        }
        if (!BlendWeights(F288, 0x1B8 - 0xF8, immediate, steps)) F29D = 0;
        ScaleHead();
    }

    /// <summary>The body parts 00780AF0 rescales (its stack table, 0-terminated): ARM0..4 00B9D1A8.., SHIRT0..4 00B9D180..,
    /// PANT0..4 00B9D158...</summary>
    private static readonly string[] BodyParts =
        ["ARM0", "ARM1", "ARM2", "ARM3", "ARM4", "SHIRT0", "SHIRT1", "SHIRT2", "SHIRT3", "SHIRT4", "PANT0", "PANT1", "PANT2", "PANT3", "PANT4"];

    /// <summary>00780AF0 (fastcall): +0x2BC or +0x2B4 null -> ReportFailIfTriggered("!BodyObj || !BodySource" 00B9D1B0,
    /// 00B9CE74, 0x521). Else the scale: for i 0..4 the body weight +0x274[i] times the AvatarData's 004C1780(i) (thunk
    /// 0040F9CA), w * v + sum per axis; an axis not above 0.0f -> LogErrorMessage("Avatar Morphing", 0x52A, "Encountered
    /// bad scale values" 00B9D114). Else per part name: +0x2B4 vt+0x70 (StorePointerResult) set with Class_ID 0: +0x2B4
    /// vt+0x70 and +0x2BC vt+0x70 of it (0047D310), 007812A0(source, dest), dest vt+0x160(y, z, x) (the asm pushes x, z,
    /// y), dest then source released; the part released. Then 0098A2D0(+0x2B4 vt+0xCC, (z, x, y)) into +0x2BC vt+0x1D0 and
    /// the copy destroyed (00988C20) and freed.</summary>
    public void ScaleBody()
    {
        if (F2BC is null || F2B4 is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B9D1B0, 0x00B9CE74, 0x521);
            return;
        }
        float sx = 0f, sy = 0f, sz = 0f;
        for (int i = 0; i < 5; i++)
        {
            float w = F274[i];
            var v = AvatarData.GetBodyMorphScale(i);
            sx = w * v.X + sx;
            sy = w * v.Y + sy;
            sz = w * v.Z + sz;
        }
        if (!(sx > 0f) || !(sy > 0f) || !(sz > 0f))
        {
            EnbRetailReport.LogErrorMessage(0x00B9D100, 0x00BDA908, 0x00B9CE74, 0x52A, 0x00B9D114, 0);
            return;
        }
        foreach (string name in BodyParts)
        {
            var part = F2B4.GetSubObjectByName(name);
            if (part is not null && part.GetClassId() == 0)
            {
                var source = F2B4.GetSubObjectByName(name);
                var dest = F2BC.GetSubObjectByName(name);
                CopyMeshPositions(source, dest);
                dest!.Scale(sy, sz, sx);
                dest.ReleaseRef();
                source?.ReleaseRef();
            }
            part?.ReleaseRef();
        }
        var tree = EnbHTreeClass.ScaleForAvatar(F2B4.GetHTree()!, new System.Numerics.Vector3(sz, sx, sy));
        ((EnbAnimatable3DObjClass)F2BC).SetHTree(tree);
        tree.Destroy();
    }

    /// <summary>0077B870's param_2 != 0 head: +0xF4 empty -> the 0x14 NLP object 0078EB50 and its vt+0 0078EC00(+0x118,
    /// +0x119) (MOVSX: signed; +0xF4 is stored before the call), else (+0xF4 set) ReportFailIfTriggered("PlayerNLP != 0"
    /// 00B9CE60, avatar.cpp 00B9CE74, 0x5F4); then +0x224 = 009D0000(00BDBB84, 0, (+0xF4 +0xC)->vt+0x20() / 2) (CDQ /
    /// SUB / SAR: the C division). No personality (+0xC null) faults on the vt+0x20 call as in retail.</summary>
    public void BuildNlp()
    {
        if (Nlp is not null)
            EnbRetailReport.ReportFailIfTriggered(0x00B9CE60, 0x00B9CE74, 0x5F4);
        else
        {
            var nlp = new EnbPlayerNlp();
            Nlp = nlp;
            nlp.Init(DataSByte(0x118), DataSByte(0x119));
        }
        F224 = EnbGameRandom.Bdbb84.Pick(0, Nlp!.Personality!.GetFidgetDelay() / 2);
    }

    /// <summary>00781EA0 (fastcall), in the asm order: the fidget delay d = (+0xF4 +0xC)->vt+0x20; +0x220 = 1; +0x2E8 set:
    /// its vt+0xA0(1), released, 0. The name (SnprintfToBuffer 0x20): +0x210 not 0 -> "sit_breathe" (00B9D2E0). Else FILD(d +
    /// +0x224) FCOMP +0x22C (C0: below or unordered) -> bored: +0x244 above 3 -> "bored" (00B9D2D8), +0x244 = 0; else
    /// "bored%d" (00B9D2CC) of 009D0000(00BDBB84, 1, 4), +0x244 + 1; then +0x22C = 0, +0x224 = 009D0000(00BDBB84, 0, d / 2)
    /// (CDQ / SUB / SAR), +0x250 / +0x258 / +0x264 / +0x268 = 0. Not below: +0x231 set -> "stand_still" (00B9D2BC); +0x314
    /// not 1 -> "breathe1" (00B9D2B0), +0x314 = 1; else i from 1: FILD 009D0000(00BDBB84, 0, 1000) FMUL 0.001f (00AEDC40)
    /// below 0.7f (00AEFBCC; C0) stops at i, past 3 the FLD 4.0f (00AEA664); __ftol into "breathe%d" (00B9D2A4) and +0x314.
    /// Then 0078F640(+0xF4, name) into 00781D10, its text (or "" 00AE70A4) to 007831C0; +0xBC set and +0xC0 or +0xC4 set:
    /// 009886B0(+0xBC), 00782FF0("" 00BDA908), 00782CA0, 00783470; the string released.</summary>
    public void PickIdleAnimation()
    {
        int delay = Nlp!.Personality!.GetFidgetDelay();
        F220 = 1;
        if (F2E8 is { } sound)
        {
            sound.SlotA0(1);
            F2E8?.Release();
            F2E8 = null;
        }
        Span<byte> numbered = stackalloc byte[0x20];
        scoped ReadOnlySpan<byte> tag;
        if (F210 != 0)
            tag = "sit_breathe\0"u8;
        else if (!((double)(delay + F224) >= F22C))
        {
            if (F244 <= 3)
            {
                tag = Numbered(numbered, "bored"u8, EnbGameRandom.Bdbb84.Pick(1, 4));
                F244++;
            }
            else
            {
                tag = "bored\0"u8;
                F244 = 0;
            }
            F22C = 0f;
            F224 = EnbGameRandom.Bdbb84.Pick(0, delay / 2);
            F250 = 0;
            F258 = 0;
            F264 = 0;
            F268 = 0;
        }
        else if (F231 != 0)
            tag = "stand_still\0"u8;
        else if (F314 != 1)
        {
            tag = "breathe1\0"u8;
            F314 = 1;
        }
        else
        {
            int i = 1;
            float value;
            while (true)
            {
                int r = EnbGameRandom.Bdbb84.Pick(0, 1000);
                if (!((float)r * 0.001f >= 0.7f))
                {
                    value = i;
                    break;
                }
                i++;
                if (i == 4)
                {
                    value = 4f;
                    break;
                }
            }
            int picked = (int)value;
            tag = Numbered(numbered, "breathe"u8, picked);
            F314 = picked;
        }
        Span<char> anim = stackalloc char[AnimNameSize];
        LoadBodyAnimation(BodyAnimName(Nlp.GetBodyAnimNumber(tag), anim));
        if (FBC is not null && (FC0[0] is not null || FC0[1] is not null))
        {
            FBC.ClearKeys();
            BuildSpeechKeys(""u8);
            BuildBlinkKeys();
            ApplyHeadMorph();
        }
    }

    /// <summary>00782FF0(text) (thiscall RET 4): s = (+0xF4 +0xC)->vt+0x18 (0078F7B0, the speech delay); the base k = 0
    /// when +0x114 is 3, else +0x114 * 0x11 (SHL 4 / ADD); +0x24C = 0; n = 00791400 (thunk 00402AC7, on [00BE856C] + 0x10)
    /// of the text into a 0xFF-entry stack array; 00988610(+0xBC, 0, +0x24C, k); +0x24C += s; per entry e of the n:
    /// 00988610(+0xBC, 0, +0x24C, e + 1 + k), +0x24C += s; then +0x24C += s and 00988610(+0xBC, 0, +0x24C, k). The frames
    /// of +0xC4 (vt+0x10) when set, else of +0xC0: +0x248 = +0x24C - frames, 0 when negative (SETS / DEC / AND). The text
    /// equal to "" (00BDA908; the inline strcmp) -> +0x24C = -1.</summary>
    public void BuildSpeechKeys(ReadOnlySpan<byte> text)
    {
        int step = Nlp!.Personality!.GetSpeechDelay();
        int kind = AvatarData.ReadInt32(0x114 - 0xF8);
        int k = kind == 3 ? 0 : kind * 0x11;
        F24C = 0;
        Span<int> sounds = stackalloc int[0x100];
        int n = EnbNlpTextSounds.Parse(text, sounds, 0xFF);
        FBC!.AddKey(0, F24C, k);
        F24C += step;
        for (int i = 0; i < n; i++)
        {
            FBC.AddKey(0, F24C, sounds[i] + 1 + k);
            F24C += step;
        }
        F24C += step;
        FBC.AddKey(0, F24C, k);
        int frames = FC0[1] is { } second ? second.GetNumFrames() : FC0[0]!.GetNumFrames();
        int rest = F24C - frames;
        F248 = rest < 0 ? 0 : rest;
        if (text.Length == 0 || text[0] == 0)
            F24C = -1;
    }

    /// <summary>00782CA0 (fastcall), with R(a, b) = 009D0000(00BDBB84, a, b): d = (+0xF4 +0xC)->vt+0x1C (0078F7D0, the
    /// blink delay), below 1 -> 1; t = the frames of +0xC4 (vt+0x10) when set, else of +0xC0, + +0x248. t below d: n = R(0,
    /// 1), w = t; else r = R(1, t / d), n = t / 4 (CDQ / AND 3 / SAR), r below it -> n = r, w = t / n (IDIV). k = +0x114 *
    /// 5; R(0, 1) when +0x208 is 1, else R(0, 3); 1 -> k + 2. Channel 1: (0, +0x240); from a = 2, n times: f = R(a, a + w -
    /// 7), (f, k), (f + 2, k + 1), (f + 4, k), a += w; (t - 1, k); +0x240 = k. Channel 2: (0, 0); from a = 0, n times: v =
    /// R(0, 1) * 2 + 1, g = R(2, w / 4), f = R(a + 1, a - g + w - 4), (f, 0), (f + 2, v), (f + g + 2, v), (f + g + 4, 0), a
    /// += w; (t - 1, 0). Each key through 00988610(+0xBC, ...).</summary>
    public void BuildBlinkKeys()
    {
        ref var random = ref EnbGameRandom.Bdbb84;
        int delay = Nlp!.Personality!.GetBlinkDelay();
        int d = 1;
        if (delay >= 1) d = delay;
        int t = (FC0[1] is { } second ? second.GetNumFrames() : FC0[0]!.GetNumFrames()) + F248;
        int n, w;
        if (t < d)
        {
            n = random.Pick(0, 1);
            w = t;
        }
        else
        {
            int r = random.Pick(1, t / d);
            n = t / 4;
            if (n >= r) n = r;
            w = t / n;
        }
        int k = AvatarData.ReadInt32(0x114 - 0xF8) * 5;
        int pick = F208 == 1 ? random.Pick(0, 1) : random.Pick(0, 3);
        if (pick == 1) k += 2;
        var morph = FBC!;
        morph.AddKey(1, 0, F240);
        if (n > 0)
        {
            int a = 2;
            for (int i = n; i != 0; i--)
            {
                int f = random.Pick(a, a + w - 7);
                morph.AddKey(1, f, k);
                morph.AddKey(1, f + 2, k + 1);
                morph.AddKey(1, f + 4, k);
                a += w;
            }
        }
        morph.AddKey(1, t - 1, k);
        F240 = k;
        morph.AddKey(2, 0, 0);
        if (n > 0)
        {
            int q = w / 4;
            int a = 0;
            for (int i = n; i != 0; i--)
            {
                int v = random.Pick(0, 1) * 2 + 1;
                int g = random.Pick(2, q);
                int f = random.Pick(a + 1, a - g + w - 4);
                morph.AddKey(2, f, 0);
                morph.AddKey(2, f + 2, v);
                morph.AddKey(2, f + g + 2, v);
                morph.AddKey(2, f + g + 4, 0);
                a += w;
            }
        }
        morph.AddKey(2, t - 1, 0);
    }

    /// <summary>00783470 (fastcall): the head name (SnprintfToBuffer 0x20): +0x100 == 0 -> "%s%sHEAD%02d" (00B9D0B8) of the
    /// gender prefix [+0x110] (00B9CD30), the race prefix [+0x108] (00B9CD38) and the signed byte +0x11C, else
    /// "ANPCHEAD%03d" (00B9D0A8) of it; +0x2BC vt+0x70 of it (StorePointerResult 00412797); found: the frames of +0xBC
    /// (vt+0x10) below 1 -> its vt+0xA0, else its vt+0x9C(+0xBC, 0, 2); then released.</summary>
    public void ApplyHeadMorph()
    {
        var name = new NameOnStack(stackalloc char[0x20]);
        if (AvatarData.ReadInt32(8) == 0)
        {
            name.Add(ModelPrefixes[AvatarData.ReadInt32(0x110 - 0xF8)]);
            name.Add(ModelPrefixes[2 + AvatarData.ReadInt32(0x108 - 0xF8)]);
            name.Add("HEAD");
            name.Add(DataSByte(0x11C), 2);
        }
        else
        {
            name.Add("ANPCHEAD");
            name.Add(DataSByte(0x11C), 3);
        }
        var head = F2BC!.GetSubObjectByName(name.Name);
        if (head is not null)
        {
            if (FBC!.GetNumFrames() < 1)
                head.SetAnimation();
            else
                head.SetAnimation(FBC, 0f, 2);
        }
        head?.ReleaseRef();
    }

    /// <summary>00781D10(this, out the string, number) (thiscall RET 8): the prefix is the AvatarData name (+0x1F8 buffer, "" when none) when its
    /// length +0x1FC is not 0, else [+0x110] of 00B9CD28 ("AMDEFAULTSKEL" 00B9CE24, "AFDEFAULTSKEL" 00B9CE14); SnprintfToBuffer(0xFF,
    /// "%s.ABANIM%02d-%02d" 00B9D28C, prefix, the signed byte +0x118, number); the out string (SharedString: allocator byte, buffer, length,
    /// capacity) built from it (empty: reset; else the buffer made to the length, the text copied, 0-terminated). Here the name stays in the
    /// caller's buffer.</summary>
    public ReadOnlySpan<char> BodyAnimName(int number, Span<char> buffer)
    {
        var name = new NameOnStack(buffer[..AnimNameSize]);
        if (AvatarData.Text is { Length: not 0 } text) name.Add(text);
        else name.Add(DefaultSkeletons[AvatarData.ReadInt32(0x110 - 0xF8)]);
        name.Add(".ABANIM");
        name.Add(DataSByte(0x118), 2);
        name.Add("-");
        name.Add(number, 2);
        return name.Name;
    }

    /// <summary>The 00B9CD28 dwords 00781D10 indexes by +0x110: "AMDEFAULTSKEL" 00B9CE24, "AFDEFAULTSKEL" 00B9CE14.</summary>
    private static readonly string[] DefaultSkeletons = ["AMDEFAULTSKEL", "AFDEFAULTSKEL"];

    /// <summary>007831C0(name) (thiscall RET 4): slot i = 1; +0xC0 null or +0x215 set: +0xC4 released, 0, +0xC9 / +0xD0 /
    /// +0xD8 = 0, +0xE0 = -1, i = 0. Slot i released, 0, +0xC8[i] / +0xCC[i] / +0xD4[i] = 0, +0xDC[i] = -1. Get_HAnim
    /// (DAT_00BFAEE0 vt+0x28) of the name into a temporary (0057B6B0 stores it as it is), the animation referenced, the
    /// slot released and set, the temporary released. None: LogErrorMessage("Avatar Animation" 00B9D364, 00BDA908,
    /// 00B9CE74, 0x87A, "Cannot Find Gesture Animation file %s for gender %d, persoanlity %d" 00B9D378, the name, +0x110,
    /// +0x118). Slot 1: +0x218 = 0.5f (DAT_00B04494); the rate (vt+0x14, FST) above 1e-4f (00AE7840; TEST AH,0x41) and
    /// frames (vt+0x10, FILD) / rate not at least +0x218 (C0: below or unordered) -> +0x218 = it; +0x21C = +0x218. Slot 0:
    /// +0x218 = +0x21C = 0. +0x215 = 0.</summary>
    public void LoadBodyAnimation(ReadOnlySpan<char> name)
    {
        int i = 1;
        if (FC0[0] is null || F215 != 0)
        {
            FC0[1]?.ReleaseRef();
            FC0[1] = null;
            FC8[1] = 0;
            FCC[1] = 0;
            FD4[1] = 0;
            FDC[1] = -1;
            i = 0;
        }
        FC0[i]?.ReleaseRef();
        FC0[i] = null;
        FC8[i] = 0;
        FCC[i] = 0;
        FD4[i] = 0;
        FDC[i] = -1;
        var temp = EnbW3DAssetManager.Instance!.GetHAnim(name);
        temp?.AddRef();
        FC0[i]?.ReleaseRef();
        FC0[i] = temp;
        temp?.ReleaseRef();
        if (FC0[i] is null)
            EnbRetailReport.LogErrorMessage(0x00B9D364, 0x00BDA908, 0x00B9CE74, 0x87A, 0x00B9D378, 0);
        else if (i == 1)
        {
            F218 = 0.5f;
            float rate = FC0[1]!.GetFrameRate();
            if (rate > 1.0E-4f)
            {
                float time = (float)FC0[1]!.GetNumFrames() / rate;
                if (!(time >= F218))
                    F218 = time;
            }
            F21C = F218;
        }
        else
        {
            F218 = 0f;
            F21C = 0f;
        }
        F215 = 0;
    }

    /// <summary>The 00B9CD30 dwords the body / head names index: +0x110 (gender) reads [+0x110] (00B9CD30), +0x108
    /// (race) reads [2 + +0x108] (00B9CD38): "AM" 00B7A544, "AF" 00B7A540, "T" 00B6E644, "J" 00B6E810, "P" 00B6E6E4.</summary>
    private static readonly string[] ModelPrefixes = ["AM", "AF", "T", "J", "P"];

    /// <summary>The hmask names 0077DA20 builds on its stack: hmask_01 00B9CFA0, hmask_02 00B9CF94, hmask_03 00B9CF88.</summary>
    private static readonly string[] HeadMaskNames = ["hmask_01", "hmask_02", "hmask_03"];

    /// <summary>SnprintfToBuffer's %0Nd of a signed value (MSVC printf: the sign counts in the width).</summary>
    internal static string Zd(int value, int width)
    {
        string digits = ((long)value < 0 ? -(long)value : value).ToString(System.Globalization.CultureInfo.InvariantCulture);
        int pad = width - (value < 0 ? 1 : 0) - digits.Length;
        return (value < 0 ? "-" : "") + (pad > 0 ? new string('0', pad) : "") + digits;
    }

    /// <summary>SnprintfToBuffer(buffer, size, ...): at most size - 1 characters.</summary>
    private static string Bounded(string text, int size) => text.Length < size ? text : text[..(size - 1)];

    private sbyte DataSByte(int objectOffset) => (sbyte)AvatarData.Bytes[objectOffset - 0xF8];

    /// <summary>0047D2E0 + the field assignment as 0077DA20 / 0077E9D0 / 0077F000 write it: the new object's reference
    /// added, the old one released, the field set, the temporary released (net: the field holds the made reference).</summary>
    private static EnbRenderObjClass? Assign(EnbRenderObjClass? old, EnbRenderObjClass? made)
    {
        made?.AddRef();
        old?.ReleaseRef();
        made?.ReleaseRef();
        return made;
    }

    /// <summary>0077DA20 (fastcall), up to its HSKEL / HANIM loop: 0077E9D0(this, +0x11A, +0x11B, 0) (signed bytes);
    /// "avcollision" (00B9CFC0) through the asset manager's Create_Render_Obj (DAT_00BFAEE0 vt+0x14) into +0x2C0; one
    /// made: RenderObjectMakeResourcesInstanceLocal(+0x2C0, 1) and +0x2BC vt+0x80(+0x2C0, "skel_reference" 00B9CFAC);
    /// 0077F000(this, +0x11C); with +0x233 == 0 and +0x104 == 0 the mask "hmask_0N" of (+0x11C % 3) (IDIV) into +0x2E4;
    /// one made: made local, +0x2BC vt+0x80(it, "K_HEAD" 00B9CF80), its vt+0x184(1). Then (0077DC0A) for i 0..2:
    /// "%sHSKEL.%sHANIM%02d" (00B9CF68, SnprintfToBuffer 0x20) of the gender prefix [+0x110] (00B9CD30, pushed twice) and
    /// i, through Get_HAnim (DAT_00BFAEE0 vt+0x28) into the stack array; any of the three null: LogErrorMessage("Avatar
    /// Creation" 00B9CF20, 00BDA908, 00B9CE74, 0x243, 00B9CF34) (the poses found are not released, as in retail); else a
    /// 0x70 00986F10 (AllocateMemory; null stays null) through 0078A3E0 (the temporary holds it, no reference added) into
    /// +0xBC (its reference + 1, the old +0xBC released, the temporary released) and 00987B90(+0xBC, 3, the three). +0x100
    /// set: return. Else the weapons 0077E0E0: +0x122 (kind 0, "WEAPLEG" 00B9CF08 / "WEAPON01" 00B9CF14 when +0x110 == 0,
    /// else "WEAPARM" 00B9CEF0 / "WEAPON04" 00B9CEFC, into +0x2D8), +0x121 (kind 0, "WEAPHIP" 00B9CED8 / "WEAPON02"
    /// 00B9CEE4, +0x2DC), +0x123 (kind 2, "WEAPBAK" 00B9CEC0 / "WEAPON03" 00B9CECC, +0x2E0), each with +0x2BC set and its
    /// byte not 0 (the byte written back). Then the parts (0077DE15), each byte read signed (MOVSX) and written back:
    /// 0077F960(HAIR 00B7AB54, +0x11D, +0x2C8), then 0077FFA0(+0x134, 0); 0077F960(EAR 00B7AB08, +0x11E, +0x2CC), (GOGGLE
    /// 00B9CEAC, +0x11F, +0x2D0), (BEARD 00B7AB40, +0x120, +0x2D4); +0x140..+0x148 stored back unchanged; for i 0..4
    /// "BEARD%d" (00B9CEB4, 0x40) through +0x2B0 vt+0x70 (StorePointerResult), a found one through 0077FEC0(it, +0x140, 0)
    /// and released; then Avatar_RebuildHeadAppearanceResources (thunk 0040D1A2). +0x2B0 null: 0077F960 reports and
    /// returns, and the 0077FFA0 vt+0x70 call on it faults, as in retail.</summary>
    public void BuildModel()
    {
        BuildBody(DataSByte(0x11A), DataSByte(0x11B), 0);
        F2C0 = Assign(F2C0, EnbW3DAssetManager.Instance!.CreateRenderObj("avcollision"));
        if (F2C0 is not null)
        {
            EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(F2C0, true);
            F2BC!.AddSubObjectToBone(F2C0, "skel_reference");
        }
        BuildHead(DataSByte(0x11C));
        if (F233 == 0 && AvatarData.Bytes[0x104 - 0xF8] == 0)
        {
            F2E4 = Assign(F2E4, EnbW3DAssetManager.Instance!.CreateRenderObj(HeadMaskNames[DataSByte(0x11C) % 3]));
            if (F2E4 is not null)
            {
                EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(F2E4, true);
                F2BC!.AddSubObjectToBone(F2E4, "K_HEAD");
                F2E4.SetHidden(true);
            }
        }
        var poses = new EnbHAnimClass?[3];
        string gender = ModelPrefixes[AvatarData.ReadInt32(0x110 - 0xF8)];
        for (int i = 0; i < 3; i++)
            poses[i] = EnbW3DAssetManager.Instance!.GetHAnim(Bounded(gender + "HSKEL." + gender + "HANIM" + Zd(i, 2), 0x20));
        if (poses[0] is null || poses[1] is null || poses[2] is null)
        {
            EnbRetailReport.LogErrorMessage(0x00B9CF20, 0x00BDA908, 0x00B9CE74, 0x243, 0x00B9CF34, 0);
            foreach (var pose in poses) pose?.ReleaseRef(); // retail leaves the ones it found; the morph owns them only when all three are there
        }
        else
        {
            var morph = new EnbHMorphAnimClass();
            morph.AddRef();
            FBC?.ReleaseRef();
            FBC = morph;
            morph.ReleaseRef();
            FBC.CreateFromPoses(3, poses);
        }
        if (AvatarData.ReadInt32(8) != 0) return;
        // +0x100 == 0: each weapon byte read signed and written back, with +0x2BC set and the byte not 0.
        sbyte w = DataSByte(0x122);
        if (F2BC is not null && w != 0)
        {
            AvatarData.Bytes[0x122 - 0xF8] = (byte)w;
            if (AvatarData.ReadInt32(0x110 - 0xF8) == 0) AttachWeapon(0, "WEAPLEG", w, "WEAPON01", ref F2D8);
            else AttachWeapon(0, "WEAPARM", w, "WEAPON04", ref F2D8);
        }
        w = DataSByte(0x121);
        if (F2BC is not null && w != 0)
        {
            AvatarData.Bytes[0x121 - 0xF8] = (byte)w;
            AttachWeapon(0, "WEAPHIP", w, "WEAPON02", ref F2DC);
        }
        w = DataSByte(0x123);
        if (F2BC is not null && w != 0)
        {
            AvatarData.Bytes[0x123 - 0xF8] = (byte)w;
            AttachWeapon(2, "WEAPBAK", w, "WEAPON03", ref F2E0);
        }
        AttachParts();
    }

    /// <summary>0077DA20's parts, inline in retail after the weapons (0077DE15..0077DF54); see <see
    /// cref="BuildModel"/>.</summary>
    public void AttachParts()
    {
        sbyte part = DataSByte(0x11D);
        AvatarData.Bytes[0x11D - 0xF8] = (byte)part;
        AttachPart("HAIR", part, ref F2C8);
        SetHairColour(AvatarData.Bytes.AsSpan(0x134 - 0xF8, 12), 0);
        part = DataSByte(0x11E);
        AvatarData.Bytes[0x11E - 0xF8] = (byte)part;
        AttachPart("EAR", part, ref F2CC);
        part = DataSByte(0x11F);
        AvatarData.Bytes[0x11F - 0xF8] = (byte)part;
        AttachPart("GOGGLE", part, ref F2D0);
        part = DataSByte(0x120);
        AvatarData.Bytes[0x120 - 0xF8] = (byte)part;
        AttachPart("BEARD", part, ref F2D4);
        for (int i = 0; i < 5; i++)
        {
            var sub = F2B0!.GetSubObjectByName(Bounded("BEARD" + Digits(i), 0x40));
            if (sub is not null)
                SetPartColour(sub, AvatarData.Bytes.AsSpan(0x140 - 0xF8, 12), 0);
            sub?.ReleaseRef();
        }
        RebuildHeadAppearanceResources();
    }

    private static string Digits(int value) => value.ToString(System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>Avatar_RebuildHeadAppearanceResources (fastcall, thunk 0040D1A2 -> 0077F750): with +0x2B0 and +0x2BC set: a
    /// set +0x2B8 removed from +0x2BC (vt+0x6C), released and 0; +0x2B8 = +0x2B0 vt+8 (Clone) through 0047D2E0 (reference +
    /// 1, old released, the temporary released); RenderObjectMakeResourcesInstanceLocal(+0x2B8, 1); 00496DB0(+0x2B8); +0x100
    /// == 0: 00780F30, 007804A0(+0x14C), 007857D0(the byte +0x124), Avatar_SetTattooAndRefreshHeadResources,
    /// 00785C00(+0x128); then +0x2BC vt+0x80(+0x2B8, "K_HEAD" 00B9CF80). Else ReportFailIfTriggered("HeadSource && BodyObj"
    /// 00B9D0C8, 00B9CE74, 0x3BD).</summary>
    public void RebuildHeadAppearanceResources()
    {
        if (F2B0 is null || F2BC is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B9D0C8, 0x00B9CE74, 0x3BD);
            return;
        }
        if (F2B8 is not null)
        {
            F2BC.RemoveSubObject(F2B8);
            F2B8.ReleaseRef();
            F2B8 = null;
        }
        F2B8 = Assign(F2B8, F2B0.Clone());
        EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(F2B8, true);
        SetLowestLod(F2B8!);
        if (AvatarData.ReadInt32(8) == 0)
        {
            ScaleHead();
            SetEyeColour(AvatarData.Bytes.AsSpan(0x14C - 0xF8, 12));
            SetFaceTexture((sbyte)AvatarData.Bytes[0x124 - 0xF8]);
            SetTattooAndRefreshHeadResources((sbyte)AvatarData.Bytes[0x125 - 0xF8]);
            SetHeadMapper(AvatarData.Bytes.AsSpan(0x128 - 0xF8, 12));
        }
        F2BC.AddSubObjectToBone(F2B8!, "K_HEAD");
    }

    /// <summary>00780F30 (fastcall): +0x2B8 or +0x2B0 null -> ReportFailIfTriggered("HeadObj == 0 || HeadSource == 0"
    /// 00B9D1F4, 00B9CE74, 0x557). Else the scale: for i 0..4 the head weight +0x288[i] times the AvatarData's 004C1930(i)
    /// (thunk 0040B3E3 on +0xF8), each axis summed as the asm does (w * v + sum, stored as a float per pass). Any axis not
    /// above DAT_00AE7244 (0.0f; FCOMP, TEST AH,0x41: unordered too) -> LogErrorMessage("Avatar Morphing" 00B9D100, 00BDA908,
    /// 00B9CE74, 0x563, "Encountered bad head scale values" 00B9D1CC). Else for i below +0x2B8 vt+0x60 (re-read each pass):
    /// +0x2B0 vt+0x64(i) (StorePointerResult) whose Class_ID (vt+0xC) is 0: +0x2B0 vt+0x64(i) and +0x2B8 vt+0x64(i)
    /// (0047D310, plain stores), 007812A0(source, dest) (thunk 004111E9), dest vt+0x160(x, y, z), dest then source released;
    /// the sub-object released. Then 0098A2D0(+0x2B0 vt+0xCC, scale) into +0x2B8 vt+0x1D0 (HLOD 0098FB00 -> 009C6450), the
    /// copy destroyed (00988C20) and freed.</summary>
    public void ScaleHead()
    {
        if (F2B8 is null || F2B0 is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B9D1F4, 0x00B9CE74, 0x557);
            return;
        }
        float sx = 0f, sy = 0f, sz = 0f;
        for (int i = 0; i < 5; i++)
        {
            float w = F288[i];
            var v = AvatarData.GetMorphScale(i);
            sx = w * v.X + sx;
            sy = w * v.Y + sy;
            sz = w * v.Z + sz;
        }
        if (!(sx > 0f) || !(sy > 0f) || !(sz > 0f))
        {
            EnbRetailReport.LogErrorMessage(0x00B9D100, 0x00BDA908, 0x00B9CE74, 0x563, 0x00B9D1CC, 0);
            return;
        }
        for (int i = 0; i < F2B8.GetNumSubObjects(); i++)
        {
            var sub = F2B0.GetSubObject(i);
            if (sub!.GetClassId() == 0)
            {
                var source = F2B0.GetSubObject(i);
                var dest = F2B8.GetSubObject(i);
                CopyMeshPositions(source, dest);
                dest!.Scale(sx, sy, sz);
                dest.ReleaseRef();
                source?.ReleaseRef();
            }
            sub.ReleaseRef();
        }
        var tree = EnbHTreeClass.ScaleForAvatar(F2B0.GetHTree()!, new System.Numerics.Vector3(sx, sy, sz));
        ((EnbAnimatable3DObjClass)F2B8).SetHTree(tree);
        tree.Destroy();
    }

    /// <summary>007812A0(source, dest) (thunk 004111E9, RET 8): either null -> ReportFailIfTriggered("!source_mesh ||
    /// !dest_mesh" 00B9D21C, 00B9CE74, 0x587). Else both models (0093EDB0, referenced; 0078A5F0 plain stores): the
    /// source model's vertex count (+0x28) positions (+0x30 data) copied over the dest model's, x, y, z each; the dest
    /// model released, then the source model.</summary>
    public static void CopyMeshPositions(EnbRenderObjClass? source, EnbRenderObjClass? dest)
    {
        if (source is null || dest is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B9D21C, 0x00B9CE74, 0x587);
            return;
        }
        var sourceModel = ((EnbMeshClass)source).Model;
        sourceModel?.AddRef();
        var destModel = ((EnbMeshClass)dest).Model;
        destModel?.AddRef();
        int count = sourceModel!.VertexCount;
        Span<System.Numerics.Vector3> from = sourceModel.Positions;
        Span<System.Numerics.Vector3> to = destModel!.Positions;
        for (int k = 0; k < count; k++) to[k] = from[k];
        destModel.ReleaseRef();
        sourceModel.ReleaseRef();
    }

    /// <summary>007857D0(this, face) (thiscall RET 4; 0077F750 pushes the byte +0x124 MOVSX): +0x2B8 null ->
    /// ReportFailIfTriggered("!HeadObj" 00B9D458, 00B9CE74, 0xBBB). Else "%s%sFACETEX%02d.tga" (00B9D440, 0x20) of
    /// 00B9CD30[+0x110], 00B9CD38[+0x108] and the face through Get_Texture (DAT_00BFAEE0 vt+0x30(name, 0, 0, 1); 0040DF3A
    /// -> 0047D010, a plain store). A texture: +0x124 = the face (low byte); for i 0..4 "head%d" (00B9D438, 0x40) of +0x2B8
    /// through vt+0x70 (StorePointerResult), 00495FD0(it, texture, 0), made local (0040C545(it, 1)) and released. Then
    /// +0x2B8 made local and the texture released.</summary>
    public void SetFaceTexture(sbyte face)
    {
        if (F2B8 is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B9D458, 0x00B9CE74, 0xBBB);
            return;
        }
        string name = Bounded(ModelPrefixes[AvatarData.ReadInt32(0x110 - 0xF8)] + ModelPrefixes[2 + AvatarData.ReadInt32(0x108 - 0xF8)]
            + "FACETEX" + Zd(face, 2) + ".tga", 0x20);
        var texture = EnbW3DAssetManager.Instance!.GetTexture(name, 0, 0, true);
        if (texture is not null)
        {
            AvatarData.Bytes[0x124 - 0xF8] = (byte)face;
            for (int i = 0; i < 5; i++)
            {
                var sub = F2B8.GetSubObjectByName(Bounded("head" + Digits(i), 0x40));
                ReplaceMaterialTexture(sub, texture, 0);
                EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(sub, true);
                sub?.ReleaseRef();
            }
        }
        EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(F2B8, true);
        texture?.ReleaseRef();
    }

    /// <summary>00495FD0(robj, texture, index) (cdecl): with both set, the material info (vt+0x148); with it: a Class_ID
    /// (vt+0xC) not 0 asserts (ReportAssertionFailure 00B724B8, 00B724F0, 0x37) and goes on; the info's texture slot (+0x24
    /// data [index]) already the texture: the info released, true. Else 009402C0 (the model +0x8C's
    /// EnbMeshModelReplaceTexture 009587E0(old, texture)), the texture referenced, the old one released, the slot = the
    /// texture, the info released; false. The slot is read and stored by index in the vector's block, a spare-capacity slot
    /// past the count included (0 when never written; the count is not touched).</summary>
    public static bool ReplaceMaterialTexture(EnbRenderObjClass? robj, EnbTextureClass? texture, int index)
    {
        if (robj is null || texture is null) return false;
        var info = robj.GetMaterialInfo();
        if (info.IsNull) return false;
        if (robj.GetClassId() != 0) EnbRetailReport.ReportAssertionFailure(0x00B724B8, 0x00B724F0, 0x37);
        var old = info.Textures[index];
        if (ReferenceEquals(old, texture))
        {
            info.ReleaseRef();
            return true;
        }
        ((EnbMeshClass)robj).Model!.ReplaceTexture(old, texture);
        texture.AddRef();
        old?.ReleaseRef();
        info.Textures.Store(index, texture);
        info.ReleaseRef();
        return false;
    }

    /// <summary>Avatar_SetTattooAndRefreshHeadResources = 007859F0(this, tattoo) (thiscall RET 4, thunk 004039AE; 0077F750 pushes
    /// the byte +0x125 MOVSX): +0x2B8 null -> ReportFailIfTriggered("!HeadObj" 00B9D458, 00B9CE74, 0xBD6). Else "ATATTOO%02d.tga"
    /// (00B9D46C, 0x20) of the tattoo through Get_Texture (DAT_00BFAEE0 vt+0x30(name, 0, 0, 1); 0040DF3A, a plain store). A
    /// texture: its +0x64 / +0x68 (U / V address) = 1; for i 0..4 "HEAD%d" (00B9D464, 0x40) of +0x2B8 through vt+0x70
    /// (StorePointerResult), 00495FD0(it, texture, 1), made local (0040C545(it, 1)) and released; +0x125 = the tattoo (low byte).
    /// Then +0x2B8 made local and the texture released.</summary>
    public void SetTattooAndRefreshHeadResources(sbyte tattoo)
    {
        if (F2B8 is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B9D458, 0x00B9CE74, 0xBD6);
            return;
        }
        var texture = EnbW3DAssetManager.Instance!.GetTexture(Bounded("ATATTOO" + Zd(tattoo, 2) + ".tga", 0x20), 0, 0, true);
        if (texture is not null)
        {
            texture.AddressU = 1;
            texture.AddressV = 1;
            for (int i = 0; i < 5; i++)
            {
                var sub = F2B8.GetSubObjectByName(Bounded("HEAD" + Digits(i), 0x40));
                ReplaceMaterialTexture(sub, texture, 1);
                EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(sub, true);
                sub?.ReleaseRef();
            }
            AvatarData.Bytes[0x125 - 0xF8] = (byte)tattoo;
        }
        EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(F2B8, true);
        texture?.ReleaseRef();
    }

    /// <summary>00785C00(this, values) (thiscall RET 4): +0x2B8 null -> ReportFailIfTriggered("!HeadObj" 00B9D458,
    /// 00B9CE74, 0xBF6). Else z = values[2] clamped: below 0.5f (DAT_00AE7930; FCOM, TEST AH,1: unordered too) 0.5f, else
    /// above 16.0f (DAT_00B0473C; TEST AH,0x41) 16.0f; scale = 1.0f (DAT_00AE7240) / z, offset = scale * 0.5f, u =
    /// -((values[0] - offset) / scale), v = -((values[1] - offset) / scale) (the asm's order, each stored as a float). For
    /// i 0..4 "HEAD%d" (00B9D464, 0x40) of +0x2B8 through vt+0x70 (StorePointerResult); a found one: its material info
    /// (vt+0x148; 00414321); with it: vertex material 0 (+0xC data [0], no test), a new 0x34 LinearOffset mapper
    /// 009329F0(rates (0, 0), (u, v), 1, (z, z), stage 1) (AllocateMemory; none stays null), the material's byte +0x6C =
    /// 1, the mapper referenced into +0x24 (stage 1; the old one released), the temporary released; the info released; the
    /// object released. Then +0x2B8 made local (0040C545(it, 1)) and +0x128..+0x130 = the three values as given.</summary>
    public void SetHeadMapper(ReadOnlySpan<byte> values)
    {
        if (F2B8 is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B9D458, 0x00B9CE74, 0xBF6);
            return;
        }
        float x = BinaryPrimitives.ReadSingleLittleEndian(values);
        float y = BinaryPrimitives.ReadSingleLittleEndian(values[4..]);
        float z = BinaryPrimitives.ReadSingleLittleEndian(values[8..]);
        if (!(z >= 0.5f)) z = 0.5f;
        else if (z > 16f) z = 16f;
        float scale = 1f / z;
        float offset = scale * 0.5f;
        float u = -((x - offset) / scale);
        float v = -((y - offset) / scale);
        for (int i = 0; i < 5; i++)
        {
            var sub = F2B8.GetSubObjectByName(Bounded("HEAD" + Digits(i), 0x40));
            if (sub is null) continue;
            var info = sub.GetMaterialInfo();
            if (!info.IsNull)
            {
                var material = info.VertexMaterials[0];
                var mapper = new EnbLinearOffsetMapperClass(new System.Numerics.Vector2(0f, 0f), new System.Numerics.Vector2(u, v), true,
                    new System.Numerics.Vector2(z, z), 1, EnbTextureMapperClass.ConstructionTime());
                material.Dirty = true;
                mapper.AddRef();
                material.Mappers[1]?.ReleaseRef();
                material.Mappers[1] = mapper;
                mapper.ReleaseRef();
                info.ReleaseRef();
            }
            sub.ReleaseRef();
        }
        EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(F2B8, true);
        values[..12].CopyTo(AvatarData.Bytes.AsSpan(0x128 - 0xF8, 12));
    }

    /// <summary>The two eye prefixes 007804A0 walks (00B9CD44..00B9CD4C): "L" 00B6E744, "R" 00B6E6B4.</summary>
    private static readonly string[] EyePrefixes = ["L", "R"];

    /// <summary>007804A0(colour) (thiscall RET 4): the three dwords to +0x14C..+0x154; with +0x2B8 set, for each prefix of
    /// 00B9CD44 (L, R) and i 0..4 "%sEYE01%d" (00B9D0F4, SnprintfToBuffer 0x20) through +0x2B8 vt+0x70
    /// (StorePointerResult); a found one: its material info (vt+0x148), vertex material 1 (+0xC data [1]) not null:
    /// 0092EDC0 (ambient) and 0092EE50 (diffuse) of the colour; the object made local (0040C545(it, 1)); the info and the
    /// object released. Vertex material 1 is read from the vector's block by index, a spare-capacity slot past the count
    /// included (0 when never written).</summary>
    public void SetEyeColour(ReadOnlySpan<byte> colour)
    {
        colour[..12].CopyTo(AvatarData.Bytes.AsSpan(0x14C - 0xF8, 12));
        if (F2B8 is null) return;
        var rgb = new System.Numerics.Vector3(BinaryPrimitives.ReadSingleLittleEndian(colour),
            BinaryPrimitives.ReadSingleLittleEndian(colour[4..]), BinaryPrimitives.ReadSingleLittleEndian(colour[8..]));
        foreach (string prefix in EyePrefixes)
        {
            for (int i = 0; i < 5; i++)
            {
                var sub = F2B8.GetSubObjectByName(Bounded(prefix + "EYE01" + Digits(i), 0x20));
                if (sub is null) continue;
                var info = sub.GetMaterialInfo();
                if (!info.IsNull && info.VertexMaterials[1] is { } material)
                {
                    material.SetAmbient(rgb);
                    material.SetDiffuse(rgb);
                }
                EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(sub, true);
                if (!info.IsNull) info.ReleaseRef();
                sub.ReleaseRef();
            }
        }
    }

    /// <summary>0077F960(name, number, slot) (thiscall RET 0xC): +0x2B0 null: ReportFailIfTriggered("HeadSource" 00B9D0E4,
    /// 00B9CE74, 0x3DD) and return. Else for i 0..4 "%s%d" (00B71D28, 0x40) of name and i through +0x2B0 vt+0x70, a found
    /// one removed (vt+0x6C) and released; the slot released and 0. DAT_00BFAE52 (PriGradientFix) set when 0; "%s%s%s%02d"
    /// (00B9D014, 0x20) of the gender prefix [+0x110], the race prefix [+0x108], name, number; Create_Render_Obj
    /// (DAT_00BFAEE0 vt+0x14) through 0047D2E0 into a temporary; the flag cleared when it was 0. Made: its vt+8 Clone
    /// through 0047D2E0 into the slot (reference + 1, old released, the temporary of the clone released),
    /// RenderObjectMakeResourcesInstanceLocal(slot, 1), 00789D80(slot, name). The made template released last. None:
    /// nothing reported.</summary>
    private void AttachPart(string name, int number, ref EnbRenderObjClass? slot)
    {
        if (F2B0 is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B9D0E4, 0x00B9CE74, 0x3DD);
            return;
        }
        for (int i = 0; i < 5; i++)
        {
            var sub = F2B0.GetSubObjectByName(Bounded(name + Digits(i), 0x40));
            if (sub is null) continue;
            F2B0.RemoveSubObject(sub);
            sub.ReleaseRef();
        }
        if (slot is not null)
        {
            slot.ReleaseRef();
            slot = null;
        }
        bool saved = EnbMeshModelClass.PriGradientFix;
        if (!saved) EnbMeshModelClass.PriGradientFix = true;
        string text = Bounded(ModelPrefixes[AvatarData.ReadInt32(0x110 - 0xF8)] + ModelPrefixes[2 + AvatarData.ReadInt32(0x108 - 0xF8)]
            + name + Zd(number, 2), 0x20);
        var made = EnbW3DAssetManager.Instance!.CreateRenderObj(text);
        if (!saved) EnbMeshModelClass.PriGradientFix = false;
        if (made is not null)
        {
            slot = Assign(slot, made.Clone());
            EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(slot, true);
            AttachPartToHead(slot, name);
        }
        made?.ReleaseRef();
    }

    /// <summary>00789D80(slot, name) (thiscall RET 8): with +0x2B0, the part and name set, for i 0..4 "%s%d" (00B71D28,
    /// 0x40) of name and i through the part's vt+0x70 (StorePointerResult). A found one with Class_ID (vt+0xC) 0: its vt+8
    /// Clone (StorePointerResult), made local (0040C545(it, 1)), its vt+0x44(0); then for lod from 0 while below the part's
    /// vt+0x1DC (0098D2E0: +0xE4, re-read each pass), for j from 0 while below its vt+0x1E0(lod) (re-read each pass): its
    /// vt+0x1E4(lod, j) the found one -> +0x2B0 vt+0x200 (0098F920)(lod, the clone, 0), +0x2B0 made local, lod = 100 (then
    /// + 1 and the test again) and the inner loop left. The clone released; the found one released. The part and the head
    /// are HLODs (vtable 00B1327C).</summary>
    private void AttachPartToHead(EnbRenderObjClass? part, string name)
    {
        if (F2B0 is null || part is null) return;
        for (int i = 0; i < 5; i++)
        {
            var sub = part.GetSubObjectByName(Bounded(name + Digits(i), 0x40));
            if (sub is not null && sub.GetClassId() == 0)
            {
                var head = (EnbHLodClass)F2B0;
                var lods = (EnbHLodClass)part;
                var copy = sub.Clone();
                EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(copy, true);
                copy.SetContainer(null);
                for (int lod = 0; lod < lods.LodCount; lod++)
                {
                    for (int j = 0; j < lods.GetLodModelCount(lod); j++)
                    {
                        if (lods.PeekLodModel(lod, j) != sub) continue;
                        head.AddLodModel(lod, copy, 0);
                        EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(F2B0, true);
                        lod = 100;
                        break;
                    }
                }
                copy.ReleaseRef();
            }
            sub?.ReleaseRef();
        }
    }

    /// <summary>0077FEC0(holder, colour, index) (thiscall RET 0xC, ECX unused), with the holder's object set: its material
    /// info (vt+0x148, StorePointerResult); with one, its vertex material index (+0xC data [index]; read as retail reads
    /// it) not null: 0092EDC0 (ambient) and 0092EE50 (diffuse) of the colour; the object made local (0040C545(it, 1)); the
    /// info released. 007802F0 / 0077FFA0 inline the same sequence with index 0.</summary>
    private static void SetPartColour(EnbRenderObjClass obj, ReadOnlySpan<byte> colour, int index)
    {
        var info = obj.GetMaterialInfo();
        if (!info.IsNull && info.VertexMaterials[index] is { } material)
        {
            var rgb = new System.Numerics.Vector3(BinaryPrimitives.ReadSingleLittleEndian(colour),
                BinaryPrimitives.ReadSingleLittleEndian(colour[4..]), BinaryPrimitives.ReadSingleLittleEndian(colour[8..]));
            material.SetAmbient(rgb);
            material.SetDiffuse(rgb);
        }
        EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(obj, true);
        if (!info.IsNull) info.ReleaseRef();
    }

    /// <summary>0077FFA0(colour, refresh) (thiscall RET 8): the three dwords to +0x134..+0x13C; for i 0..4 "HAIR%d"
    /// (00B9D0A0, 0x40) through +0x2B0 vt+0x70, a found one coloured as 0077FEC0 with index 0 and released; the three
    /// dwords to +0x140..+0x148; the same for "BEARD%d" (00B9CEB4); refresh != 0:
    /// Avatar_RebuildHeadAppearanceResources.</summary>
    public void SetHairColour(ReadOnlySpan<byte> colour, byte refresh)
    {
        colour[..12].CopyTo(AvatarData.Bytes.AsSpan(0x134 - 0xF8, 12));
        for (int i = 0; i < 5; i++)
        {
            var sub = F2B0!.GetSubObjectByName(Bounded("HAIR" + Digits(i), 0x40));
            if (sub is not null) SetPartColour(sub, colour, 0);
            sub?.ReleaseRef();
        }
        colour[..12].CopyTo(AvatarData.Bytes.AsSpan(0x140 - 0xF8, 12));
        for (int i = 0; i < 5; i++)
        {
            var sub = F2B0!.GetSubObjectByName(Bounded("BEARD" + Digits(i), 0x40));
            if (sub is not null) SetPartColour(sub, colour, 0);
            sub?.ReleaseRef();
        }
        if (refresh != 0) RebuildHeadAppearanceResources();
    }

    /// <summary>007802F0(colour, refresh) (thiscall RET 8): the three dwords to +0x140..+0x148; for i 0..4 "BEARD%d"
    /// (00B9CEB4, 0x40) through +0x2B0 vt+0x70, a found one coloured as 0077FEC0 with index 0 and released; refresh != 0:
    /// Avatar_RebuildHeadAppearanceResources.</summary>
    public void SetBeardColour(ReadOnlySpan<byte> colour, byte refresh)
    {
        colour[..12].CopyTo(AvatarData.Bytes.AsSpan(0x140 - 0xF8, 12));
        for (int i = 0; i < 5; i++)
        {
            var sub = F2B0!.GetSubObjectByName(Bounded("BEARD" + Digits(i), 0x40));
            if (sub is not null) SetPartColour(sub, colour, 0);
            sub?.ReleaseRef();
        }
        if (refresh != 0) RebuildHeadAppearanceResources();
    }

    /// <summary>0077E0E0(kind, name, number, bone, slot) (thiscall RET 0x14): a set slot is removed from +0x2BC
    /// (vt+0x6C), released and cleared. The name (SnprintfToBuffer 0x20): kind 0 "%s%s%s%02d" (00B9D014) of the gender
    /// prefix [+0x110] (00B9CD30), the race prefix [+0x108] (00B9CD38), name, number; kind 1 "a%s%s%02d" (00B9D008) of
    /// the race prefix, name, number; else "a%s%02d" (00B9CFFC) of name, number. DAT_00BFAE52 (PriGradientFix) saved in
    /// the number's stack slot and set when 0; Create_Render_Obj (DAT_00BFAEE0 vt+0x14) through 0047D2E0 into the slot
    /// (reference + 1, old released, temporary released); the flag cleared when it was 0. Made:
    /// RenderObjectMakeResourcesInstanceLocal(it, 1), +0x2BC vt+0x80(it, bone). None: LogInfoMessage("Avatar Creation"
    /// 00B9CF20, 00BDA908, 00B9CE74, 0x280, "Avatar asset file does not exists %s" 00B9CFD0, the name).</summary>
    private void AttachWeapon(int kind, string name, int number, string bone, ref EnbRenderObjClass? slot)
    {
        if (slot is not null)
        {
            F2BC!.RemoveSubObject(slot);
            slot.ReleaseRef();
            slot = null;
        }
        string text;
        if (kind == 0)
            text = ModelPrefixes[AvatarData.ReadInt32(0x110 - 0xF8)] + ModelPrefixes[2 + AvatarData.ReadInt32(0x108 - 0xF8)] + name + Zd(number, 2);
        else if (kind == 1)
            text = "a" + ModelPrefixes[2 + AvatarData.ReadInt32(0x108 - 0xF8)] + name + Zd(number, 2);
        else
            text = "a" + name + Zd(number, 2);
        text = Bounded(text, 0x20);
        bool saved = EnbMeshModelClass.PriGradientFix;
        if (!saved) EnbMeshModelClass.PriGradientFix = true;
        slot = Assign(slot, EnbW3DAssetManager.Instance!.CreateRenderObj(text));
        if (!saved) EnbMeshModelClass.PriGradientFix = false;
        if (slot is not null)
        {
            EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(slot, true);
            F2BC!.AddSubObjectToBone(slot, bone);
            return;
        }
        // The argument is the name buffer on retail's stack; the port has no address for it.
        EnbRetailReport.LogInfoMessage(0x00B9CF20, 0x00BDA908, 0x00B9CE74, 0x280, 0x00B9CFD0, 0);
    }

    /// <summary>0077E9D0(this, a, b, c) (thiscall, RET 0xC): +0x11B = b, +0x11A = a. With +0x2BC set: its vt+0x6C
    /// Remove_Sub_Object of +0x2B8, +0x2DC, +0x2D8, +0x2E0, +0x2C0, +0x2C4 (each set one), its vt+0xC0 Release_Bone(vt+0xB0
    /// Get_Bone_Index("K_Head" 00B9CEA4)), its vt+0x38, released, 0. +0x2B4 released and 0. DAT_00BFAE52 (PriGradientFix) set
    /// for the creation and restored when it was 0: +0x100 == 0: "%s%sBODY%02d%02d" (00B9D060) of the gender and race
    /// prefixes, a, b; else "ANPCBODY%03d" (00B9D050) of a; Create_Render_Obj into +0x2B4. None: LogErrorMessage("Avatar
    /// Creation" 00B9CF20, 00BDA908, 00B9CE74, 0x33A, 00B9D024, the name) and return. Else made local, +0x2BC = its vt+8
    /// Clone, made local, 00496DB0(+0x2BC); this vt+0x14(+0x2BC vt+0x10), vt+0x1C(+0x2BC vt+0x18), vt+0x100; +0x2B8 on K_HEAD,
    /// +0x2DC on WEAPON02, +0x2E0 on WEAPON03, +0x2C0 and +0x2C4 on skel_reference (each set one, vt+0x80); +0x2D8 on WEAPON01
    /// (+0x110 == 0) or WEAPON04; +0x234 = the K_HEAD transform's +0x2C - the skel_reference transform's +0x2C (vt+0xB8, FLD /
    /// FSUB); c != 0: 00781410(this, 1, 0).</summary>
    public void BuildBody(sbyte a, sbyte b, byte c)
    {
        AvatarData.Bytes[0x11B - 0xF8] = (byte)b;
        AvatarData.Bytes[0x11A - 0xF8] = (byte)a;
        if (F2BC is { } model)
        {
            if (F2B8 is not null) model.RemoveSubObject(F2B8);
            if (F2DC is not null) model.RemoveSubObject(F2DC);
            if (F2D8 is not null) model.RemoveSubObject(F2D8);
            if (F2E0 is not null) model.RemoveSubObject(F2E0);
            if (F2C0 is not null) model.RemoveSubObject(F2C0);
            if (F2C4 is not null) model.RemoveSubObject(F2C4);
            model.ReleaseBone(model.GetBoneIndex("K_Head"));
            model.RemoveFromScene();
            F2BC.ReleaseRef();
            F2BC = null;
        }
        if (F2B4 is not null)
        {
            F2B4.ReleaseRef();
            F2B4 = null;
        }
        bool saved = EnbMeshModelClass.PriGradientFix;
        string name;
        if (AvatarData.ReadInt32(8) == 0)
        {
            if (!saved) EnbMeshModelClass.PriGradientFix = true;
            name = Bounded(ModelPrefixes[AvatarData.ReadInt32(0x110 - 0xF8)] + ModelPrefixes[2 + AvatarData.ReadInt32(0x108 - 0xF8)]
                + "BODY" + Zd(a, 2) + Zd(b, 2), 0x20);
        }
        else
        {
            if (!saved) EnbMeshModelClass.PriGradientFix = true;
            name = Bounded("ANPCBODY" + Zd(a, 3), 0x20);
        }
        F2B4 = Assign(F2B4, EnbW3DAssetManager.Instance!.CreateRenderObj(name));
        if (!saved) EnbMeshModelClass.PriGradientFix = false;
        if (F2B4 is null)
        {
            // The argument is the name buffer on retail's stack, which the format's "%s" prints.
            EnbRetailReport.LogErrorMessage(0x00B9CF20, 0x00BDA908, 0x00B9CE74, 0x33A, 0x00B9D024,
                System.Text.Encoding.Latin1.GetBytes(name));
            return;
        }
        EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(F2B4, true);
        F2BC = Assign(F2BC, F2B4.Clone());
        EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(F2BC, true);
        SetLowestLod(F2BC!);
        SetName(F2BC!.GetName());
        SetBaseModelName(F2BC.GetBaseModelName());
        UpdateObjSpaceBoundingVolumes();
        if (F2B8 is not null) F2BC.AddSubObjectToBone(F2B8, "K_HEAD");
        if (F2DC is not null) F2BC.AddSubObjectToBone(F2DC, "WEAPON02");
        if (F2E0 is not null) F2BC.AddSubObjectToBone(F2E0, "WEAPON03");
        if (F2C0 is not null) F2BC.AddSubObjectToBone(F2C0, "skel_reference");
        if (F2C4 is not null) F2BC.AddSubObjectToBone(F2C4, "skel_reference");
        if (AvatarData.ReadInt32(0x110 - 0xF8) == 0 && F2D8 is not null)
            F2BC.AddSubObjectToBone(F2D8, "WEAPON01");
        else if (F2D8 is not null)
            F2BC.AddSubObjectToBone(F2D8, "WEAPON04");
        float head = F2BC.GetBoneTransform("K_HEAD").M34;
        F234 = head - F2BC.GetBoneTransform("skel_reference").M34;
        if (c != 0)
            BlendBodyWeights(1, 0);
    }

    /// <summary>00496DB0(obj) (cdecl): vt+0x120 Set_LOD_Level(vt+0x128 Get_LOD_Count - 1); then for each of the
    /// vt+0x60 sub-objects the vt+0x64 one (its reference added) through 00496DB0 and released.</summary>
    public static void SetLowestLod(EnbRenderObjClass obj)
    {
        obj.SetLodLevel(obj.GetLodCount() - 1);
        int count = obj.GetNumSubObjects();
        for (int i = 0; i < count; i++)
        {
            var sub = obj.GetSubObject(i);
            SetLowestLod(sub!);
            sub?.ReleaseRef();
        }
    }

    /// <summary>0077F000(this, v) (thiscall): +0x11C = v. With +0x2BC set: with +0x2B0 set, for each set part +0x2C8 /
    /// +0x2CC / +0x2D0 / +0x2D4 its "%s%d" 0..4 sub-objects of +0x2B0 removed (vt+0x70 / vt+0x6C) and released (the parts
    /// kept), then +0x2B0 released and 0. DAT_00BFAE52 set around the creation: +0x100 == 0: "%s%sHEAD%02d" (00B9D0B8) of
    /// the gender and race prefixes and +0x11C, else "ANPCHEAD%03d" (00B9D0A8); Create_Render_Obj into +0x2B0. None:
    /// LogErrorMessage(00B9CF20, 00BDA908, 00B9CE74, 0x39C, 00B9D074, the name). Else made local; with +0x2B0 set: +0x2C8
    /// set: 00789D80(+0x2C8, HAIR), +0x134..+0x13C stored back unchanged, for i 0..4 "HAIR%d" (00B9D0A0) through +0x2B0
    /// vt+0x70, a found one through 0077FEC0(it, +0x134, 0), each released by 004740B0, then 007802F0(+0x134, 0); +0x2CC:
    /// 00789D80(EAR); +0x2D0: 00789D80(GOGGLE); +0x2D4: 00789D80(BEARD), +0x140..+0x148 = +0x134..+0x13C, the five
    /// "BEARD%d" through 0077FEC0(it, +0x134, 0) and 004740B0 (0077F4DF). Then
    /// Avatar_RebuildHeadAppearanceResources.</summary>
    public void BuildHead(sbyte v)
    {
        AvatarData.Bytes[0x11C - 0xF8] = (byte)v;
        if (F2BC is null) return;
        if (F2B0 is not null)
        {
            RemovePartSubObjects(F2C8, 0);
            RemovePartSubObjects(F2CC, 1);
            RemovePartSubObjects(F2D0, 2);
            RemovePartSubObjects(F2D4, 3);
            F2B0?.ReleaseRef();
            F2B0 = null;
        }
        bool saved = EnbMeshModelClass.PriGradientFix;
        string name;
        if (!saved) EnbMeshModelClass.PriGradientFix = true;
        if (AvatarData.ReadInt32(8) == 0)
            name = Bounded(ModelPrefixes[AvatarData.ReadInt32(0x110 - 0xF8)] + ModelPrefixes[2 + AvatarData.ReadInt32(0x108 - 0xF8)]
                + "HEAD" + Zd(DataSByte(0x11C), 2), 0x20);
        else
            name = Bounded("ANPCHEAD" + Zd(DataSByte(0x11C), 3), 0x20);
        F2B0 = Assign(F2B0, EnbW3DAssetManager.Instance!.CreateRenderObj(name));
        if (!saved) EnbMeshModelClass.PriGradientFix = false;
        if (F2B0 is null)
        {
            // The argument is the name buffer on retail's stack, which the format's "%s" prints.
            EnbRetailReport.LogErrorMessage(0x00B9CF20, 0x00BDA908, 0x00B9CE74, 0x39C, 0x00B9D074,
                System.Text.Encoding.Latin1.GetBytes(name));
            return;
        }
        EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(F2B0, true);
        if (F2B0 is not null)
        {
            if (F2C8 is not null)
            {
                AttachPartToHead(F2C8, "HAIR");
                for (int i = 0; i < 5; i++)
                {
                    var sub = F2B0.GetSubObjectByName(Bounded("HAIR" + Digits(i), 0x40));
                    if (sub is not null) SetPartColour(sub, AvatarData.Bytes.AsSpan(0x134 - 0xF8, 12), 0);
                    sub?.ReleaseRef();
                }
                SetBeardColour(AvatarData.Bytes.AsSpan(0x134 - 0xF8, 12), 0);
            }
            if (F2CC is not null) AttachPartToHead(F2CC, "EAR");
            if (F2D0 is not null) AttachPartToHead(F2D0, "GOGGLE");
            if (F2D4 is not null)
            {
                AttachPartToHead(F2D4, "BEARD");
                AvatarData.Bytes.AsSpan(0x134 - 0xF8, 12).CopyTo(AvatarData.Bytes.AsSpan(0x140 - 0xF8, 12));
                for (int i = 0; i < 5; i++)
                {
                    var sub = F2B0.GetSubObjectByName(Bounded("BEARD" + Digits(i), 0x40));
                    if (sub is not null) SetPartColour(sub, AvatarData.Bytes.AsSpan(0x134 - 0xF8, 12), 0);
                    sub?.ReleaseRef();
                }
            }
        }
        RebuildHeadAppearanceResources();
    }

    private void RemovePartSubObjects(EnbRefCountClass? part, int name)
    {
        if (part is null || F2B0 is null) return;
        for (int i = 0; i < 5; i++)
        {
            var sub = F2B0.GetSubObjectByName(PartNames[name] + i.ToString(System.Globalization.CultureInfo.InvariantCulture));
            if (sub is null) continue;
            F2B0.RemoveSubObject(sub);
            sub.ReleaseRef();
        }
    }

    /// <summary>The four part names 0077D4A0 formats with "%s%d" (00B71D28): HAIR 00B7AB54, EAR 00B7AB08, GOGGLE
    /// 00B9CEAC, BEARD 00B7AB40.</summary>
    private static readonly string[] PartNames = ["HAIR", "EAR", "GOGGLE", "BEARD"];

    /// <summary>0077D4A0 (fastcall): for +0x2C8, +0x2CC, +0x2D0, +0x2D4 in order, one that is set: with +0x2B0 set, for i
    /// 0..4 the name "%s%d" of the part's name and i, +0x2B0 vt+0x70 (Get_Sub_Object_By_Name) of it; a found one is removed
    /// (+0x2B0 vt+0x6C) and released; then the part released and 0. Then +0x2B0 and +0x2B4 released and 0 when set; +0x233 =
    /// 0.</summary>
    public void ReleaseParts()
    {
        F2C8 = ReleasePart(F2C8, 0);
        F2CC = ReleasePart(F2CC, 1);
        F2D0 = ReleasePart(F2D0, 2);
        F2D4 = ReleasePart(F2D4, 3);
        if (F2B0 is { } model)
        {
            model.ReleaseRef();
            F2B0 = null;
        }
        if (F2B4 is { } held)
        {
            held.ReleaseRef();
            F2B4 = null;
        }
        F233 = 0;
    }

    private EnbRenderObjClass? ReleasePart(EnbRenderObjClass? part, int name)
    {
        if (part is null) return null;
        if (F2B0 is not null)
        {
            for (int i = 0; i < 5; i++)
            {
                var sub = F2B0.GetSubObjectByName(PartNames[name] + i.ToString(System.Globalization.CultureInfo.InvariantCulture));
                if (sub is null) continue;
                F2B0.RemoveSubObject(sub);
                sub.ReleaseRef();
            }
        }
        part.ReleaseRef();
        return null;
    }

    /// <summary>vt+8 Clone 0077C870: AllocateMemory(900) and the copy 0077C8F0.</summary>
    public override EnbRenderObjClass Clone() => new EnbClientAvatarObject(this);

    /// <summary>0077C8F0(source) (thiscall), in the asm order: the composite copy 00985EF0; +0xBC and the two +0xC0 slots
    /// copied and referenced; +0xC8 (a word), +0xCC..+0xE4; the +0xE8 vtables (004C4430's 00B046F4, then 00AEBAA8) with
    /// +0xEC / +0xF0; +0xF4 (the NLP pointer, not referenced); AvatarData_CopyCtor 004BED80 at +0xF8; +0x204..+0x29D
    /// (dwords and bytes, the weights +0x274 / +0x288 five dwords each); +0x2A0; the +0x2A4 vector copied into storage of
    /// exactly its count (0078A890 per dword); +0x2B0..+0x2E4 copied and referenced (+4); +0x2E8 referenced through its
    /// +0x14 count; +0x2EC..+0x314; the +0x318 / +0x324 lists: the allocator byte, a new self-linked 0xC sentinel and
    /// size 0, then each source node's value put before the new sentinel (read once: 0078A6B0), so in the source's order;
    /// +0x330..+0x36C; +0x370 / +0x374 copied and referenced; +0x378..+0x380; the vtables 00B044D0 / 00B044B8 / 00B044B4
    /// last.</summary>
    private EnbClientAvatarObject(EnbClientAvatarObject source) : base(source)
    {
        try
        {
            FBC = source.FBC;
            FBC?.AddRef();
            for (int i = 0; i < 2; i++)
            {
                FC0[i] = source.FC0[i];
                FC0[i]?.AddRef();
            }
            FC8[0] = source.FC8[0]; FC8[1] = source.FC8[1];
            FCC[0] = source.FCC[0]; FCC[1] = source.FCC[1];
            FD4[0] = source.FD4[0]; FD4[1] = source.FD4[1];
            FDC[0] = source.FDC[0]; FDC[1] = source.FDC[1];
            FE4 = source.FE4;
            FE8 = new EnbChatEditStream();
            unsafe { FE8.CopyFrom(source.FE8.Buffer, false); } // retail copies the pointer, and the second of the two destructors frees the bytes again
            Nlp = source.Nlp;
            AvatarData = EnbClientAvatarData.Copy(source.AvatarData);
            F204 = source.F204; F208 = source.F208; F20C = source.F20C; F210 = source.F210;
            F214 = source.F214; F215 = source.F215;
            F218 = source.F218; F21C = source.F21C;
            F220 = source.F220; F221 = source.F221;
            F224 = source.F224; F228 = source.F228; F22C = source.F22C;
            F230 = source.F230; F231 = source.F231; F232 = source.F232; F233 = source.F233;
            F234 = source.F234; F238 = source.F238; F23C = source.F23C; F240 = source.F240; F244 = source.F244;
            F248 = source.F248; F24C = source.F24C; F250 = source.F250; F254 = source.F254; F258 = source.F258;
            F25C = source.F25C; F260 = source.F260; F264 = source.F264; F268 = source.F268; F26C = source.F26C;
            F270 = source.F270;
            Array.Copy(source.F274, F274, 5);
            Array.Copy(source.F288, F288, 5);
            F29C = source.F29C; F29D = source.F29D;
            F2A0 = source.F2A0;
            F2A4 = EnbStdVector<EnbAvatarQueuedLine?>.CopyOf(source.F2A4);
            F2B0 = Ref(source.F2B0); F2B4 = Ref(source.F2B4); F2B8 = Ref(source.F2B8); F2BC = Ref(source.F2BC);
            F2C0 = Ref(source.F2C0); F2C4 = Ref(source.F2C4); F2C8 = Ref(source.F2C8); F2CC = Ref(source.F2CC);
            F2D0 = Ref(source.F2D0); F2D4 = Ref(source.F2D4); F2D8 = Ref(source.F2D8); F2DC = Ref(source.F2DC);
            F2E0 = Ref(source.F2E0); F2E4 = Ref(source.F2E4);
            F2E8 = source.F2E8;
            F2E8?.AddRef();
            F2EC = source.F2EC; F2F0 = source.F2F0;
            F2F4 = source.F2F4; F2F5 = source.F2F5;
            F2F8 = source.F2F8;
            F2FC = source.F2FC; F300 = source.F300; F304 = source.F304;
            F308 = source.F308; F30C = source.F30C; F310 = source.F310; F314 = source.F314;
            CopyWays(source);
            Array.Copy(source.F330, F330, 12);
            F360 = source.F360; F364 = source.F364; F368 = source.F368;
            F36C = source.F36C;
            F370 = source.F370;
            F370?.AddRef();
            F374 = source.F374;
            F374?.AddRef();
            F378 = source.F378;
            F37C = source.F37C; F380 = source.F380;
        }
        catch
        {
            // Not in retail: nobody has the object yet, so it goes with what it has.
            if (HasNoWays) FreeFields();
            else ReleaseRef();
            throw;
        }
    }

    // A render-object pointer copied with its +4 count + 1.
    private static EnbRenderObjClass? Ref(EnbRenderObjClass? obj)
    {
        obj?.AddRef();
        return obj;
    }

    /// <summary>vt+0xC Class_ID 004628B0: -1.</summary>
    public override int GetClassId() => -1;
}
