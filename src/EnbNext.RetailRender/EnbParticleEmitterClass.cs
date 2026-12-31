using System.Numerics;
using EnbNext.RetailMath;

namespace EnbNext.RetailRender;

/// <summary>ParticleEmitterClass (0x100 bytes, vtable 00B12CD8, with 00B12CC4 at +8 and 00B12CC0 at +0x10; Class_ID 0xF).
/// The particles live in the ParticleBufferClass at +0xF8, which the constructor 0097D180 builds. The base +0x1B8 slot 00942840 and this type's override 0097F4B0 (the
/// texture-name list) have no counterpart in the wall's RenderObjClass yet.</summary>
public sealed unsafe class EnbParticleEmitterClass : EnbRenderObjClass
{
    /// <summary>DAT_00BBB58C: the remove-on-complete default (1 in the exe) the constructor copies into +0xF0.</summary>
    public static bool DefaultRemoveOnComplete = true;

    /// <summary>00AE73B4.</summary>
    private const float Thousand = 1000f;
    /// <summary>00AE7E14 (0x3A83126F).</summary>
    private static readonly float Milli = BitConverter.UInt32BitsToSingle(0x3A83126F);
    /// <summary>00AE7240 / 00AE9AA0 (1.0).</summary>
    private const float One = 1f;
    /// <summary>00AE8728 (0.5 as a double; one rounding at the 24-bit precision).</summary>
    private const float Half = 0.5f;
    /// <summary>The 1e6 (0x49742400) the constructor passes to 0097D450.</summary>
    private const float Million = 1000000f;
    /// <summary>00BB7698: the next-axis table {1, 2, 0} of 008D2710.</summary>
    private static readonly int[] NextAxis = [1, 2, 0];

    /// <summary>The fields without a reference, at their places in retail's object: one block of the retail heap from the constructor to the destructor. The names below lead there; after the
    /// destructor there is none, and a look at one is a fault.</summary>
    private struct State
    {
        /// <summary>+0x8C: the milliseconds between emissions (1000 / rate, 1000 for a rate not above 0).</summary>
        public int EmitRate;
        /// <summary>+0x90: particles per emission (0 becomes 1).</summary>
        public int BurstSize;
        /// <summary>+0x94: the one-time burst size (1).</summary>
        public int OneTimeBurstSize;
        /// <summary>+0x98: the one-time burst pending flag (0).</summary>
        public bool OneTimeBurst;
        /// <summary>+0xA0..+0xA8: the base velocity, per millisecond (* 00AE7E14).</summary>
        public Vector3 BaseVel;
        /// <summary>+0xB0: the outward velocity, per millisecond.</summary>
        public float OutwardVel;
        /// <summary>+0xB4: the velocity inherit factor (stored as passed).</summary>
        public float VelInheritFactor;
        /// <summary>+0xB8: the emission time left over (starts at +0xF4).</summary>
        public int EmitRemain;
        /// <summary>+0xBC..+0xC8: the previous orientation quaternion (0, 0, 0, 1).</summary>
        public Quaternion PrevQ;
        /// <summary>+0xCC..+0xD4: the previous translation.</summary>
        public Vector3 PrevOrig;
        /// <summary>+0xD8: emitting.</summary>
        public bool Active;
        /// <summary>+0xD9: no frame update has stored the start transform yet (1).</summary>
        public bool FirstTime;
        /// <summary>+0xDA: the buffer still has to be added to the scene (1).</summary>
        public bool BufferSceneNeeded;
        /// <summary>+0xDC: particles still to emit (the maximum).</summary>
        public int ParticlesLeft;
        /// <summary>+0xE0: the maximum particle count (0: no limit).</summary>
        public int MaxParticles;
        /// <summary>+0xE4: the count limit was reached.</summary>
        public bool Complete;
        /// <summary>+0xF0: remove from the scene once complete (DAT_00BBB58C).</summary>
        public bool RemoveOnComplete;
        /// <summary>+0xF1: set by the scene-field writer, cleared by the clear.</summary>
        public bool InScene;
        /// <summary>+0xF2: the group id, bumped by each start and copied into the buffer's +0x2B4.</summary>
        public byte GroupId;
        /// <summary>+0xF4: ftol(the start time * 1000.0f), 0 for a time not above 0; also the first +0xB8.</summary>
        public int InitialRemain;
        /// <summary>+0xFC: invisible (0).</summary>
        public bool Invisible;
        /// <summary>+0xFD: the last constructor argument; set, the transform and position writers pass the new value on to
        /// the buffer, and vt+0x1C4 takes its other branch (0097EB80).</summary>
        public bool BufferFollowsTransform;
    }

    private State* _state = MakeState();

    private static State* MakeState()
    {
        var state = EnbRetailHeap.AllocateMemory<State>();
        *state = default;
        state->PrevQ = new(0f, 0f, 0f, 1f);
        state->FirstTime = true;
        state->BufferSceneNeeded = true;
        return state;
    }

    private void FreeState()
    {
        EnbRetailHeap.FreeMemory(_state);
        _state = null;
    }

    public ref int EmitRate => ref _state->EmitRate;
    public ref int BurstSize => ref _state->BurstSize;
    public ref int OneTimeBurstSize => ref _state->OneTimeBurstSize;
    public ref bool OneTimeBurst => ref _state->OneTimeBurst;
    public ref Vector3 BaseVel => ref _state->BaseVel;
    public ref float OutwardVel => ref _state->OutwardVel;
    public ref float VelInheritFactor => ref _state->VelInheritFactor;
    public ref int EmitRemain => ref _state->EmitRemain;
    public ref Quaternion PrevQ => ref _state->PrevQ;
    public ref Vector3 PrevOrig => ref _state->PrevOrig;
    public ref bool Active => ref _state->Active;
    public ref bool FirstTime => ref _state->FirstTime;
    public ref bool BufferSceneNeeded => ref _state->BufferSceneNeeded;
    public ref int ParticlesLeft => ref _state->ParticlesLeft;
    public ref int MaxParticles => ref _state->MaxParticles;
    public ref bool Complete => ref _state->Complete;
    public ref bool RemoveOnComplete => ref _state->RemoveOnComplete;
    public ref bool InScene => ref _state->InScene;
    public ref byte GroupId => ref _state->GroupId;
    public ref int InitialRemain => ref _state->InitialRemain;
    public ref bool Invisible => ref _state->Invisible;
    public ref bool BufferFollowsTransform => ref _state->BufferFollowsTransform;

    /// <summary>+0x9C: the creation-volume randomizer (owned).</summary>
    public EnbVector3Randomizer? PosRand;
    /// <summary>+0xAC: the velocity randomizer (owned; scaled by 0.001 at construction).</summary>
    public EnbVector3Randomizer? VelRand;
    /// <summary>+0xE8: the name (strdup of "ParticleEmitter" 00BBB590).</summary>
    public string? NameString;
    /// <summary>+0xEC: the user string (null).</summary>
    public string? UserString;
    /// <summary>+0xF8: the particle buffer (counted; its +0x214 is this emitter).</summary>
    public EnbParticleBufferClass? Buffer;

    /// <summary>0097D180(rate, burst, creation randomizer, base velocity x / y / z, velocity randomizer, outward velocity, inherit
    /// factor, colour, opacity, size, rotation, orientation random, frame, blur time, acceleration x / y / z, maximum age, start
    /// time, texture, shader, maximum particles, maximum buffer size, ping-pong, render mode, frame mode, line properties, +0xFD)
    /// (thiscall, RET 0x78; the stack mapped): the base 00941880; the fields above; vt 00B12CD8; maximum age not above 0 (or NaN)
    /// -&gt; 1.0f; the velocity randomizer's Scale (vt+0x10) by 0.001f (00AE7E14), unchecked; +0xB8 = +0xF4; count = ftol(((age +
    /// 1.0f) FIMUL burst) * rate), clamped down to each positive maximum (particles, then buffer size), at least 2; a 0x2B8 buffer
    /// 0095BA90(this, count, colour, opacity, size, rotation, orientation random, frame, blur time, 0097D450(acceleration, 1e6) =
    /// acceleration * (1.0f / 1e6f), age, texture, shader (00497330 copy), ping-pong, render mode, frame mode, line properties) to
    /// +0xF8.</summary>
    public EnbParticleEmitterClass(float emitRate, int burstSize, EnbVector3Randomizer? posRand, Vector3 baseVel,
        EnbVector3Randomizer? velRand, float outwardVel, float velInheritFactor, EnbParticleProperty<Vector3> color,
        EnbParticleProperty<float> opacity, EnbParticleProperty<float> size, EnbParticleProperty<float> rotation,
        float orientationRandom, EnbParticleProperty<float> frame, EnbParticleProperty<float> blurTime, Vector3 accel,
        float maxAge, float startTime, EnbTextureClass? texture, uint shader, int maxParticles, int maxBufferSize,
        bool pingPong, int renderMode, int frameMode, EnbParticleLineProperties? lineProperties,
        bool bufferFollowsTransform)
    {
        try
        {
            if (RateFault(ref emitRate) is { } fault) Tell(fault);
            // Retail's ftol gives 0 for a rate above 1000 and for one so small that the time does not fit; 0 would never end EmitMoving and EmitStatic.
            float interval = Thousand / emitRate;
            EmitRate = !(emitRate > 0f) ? 1000 : interval < int.MaxValue ? (int)EnbX87.Ftol(interval) : int.MaxValue;
            if ((uint)burstSize > MostParticles) // not in retail
            {
                Tell($"an emitter of {(uint)burstSize} particles in one step, {MostParticles} are made");
                burstSize = MostParticles;
            }
            BurstSize = burstSize == 0 ? 1 : burstSize;
            OneTimeBurstSize = 1;
            OneTimeBurst = false;
            PosRand = posRand;
            BaseVel = new Vector3(baseVel.X * Milli, baseVel.Y * Milli, baseVel.Z * Milli);
            VelRand = velRand;
            OutwardVel = outwardVel * Milli;
            VelInheritFactor = velInheritFactor;
            EmitRemain = 0;
            ParticlesLeft = maxParticles;
            MaxParticles = maxParticles;
            Complete = false;
            NameString = "ParticleEmitter";
            UserString = null;
            RemoveOnComplete = DefaultRemoveOnComplete;
            InScene = false;
            GroupId = 0;
            InitialRemain = startTime > 0f ? (int)EnbX87.Ftol(startTime * Thousand) : 0;
            long most = (long)EmitRate * Math.Max(1, MostParticles / BurstSize);
            if (startTime * Thousand > most) // not in retail: the first frame makes all of them, up to 2^32 steps
            {
                Tell(FormattableString.Invariant($"an emitter that starts {startTime} seconds ahead, {MostParticles} particles at most are made for it"));
                InitialRemain = (int)Math.Min(most, int.MaxValue);
            }
            Buffer = null;
            Invisible = false;
            BufferFollowsTransform = bufferFollowsTransform;
            if (!(maxAge > 0f)) maxAge = One;
            VelRand!.Scale(Milli);
            EmitRemain = InitialRemain;
            int count = (int)EnbX87.Ftol(EnbX87.MulI32(BurstSize, maxAge + One) * emitRate);
            if (maxParticles > 0 && count >= maxParticles) count = maxParticles;
            if (maxBufferSize > 0 && count >= maxBufferSize) count = maxBufferSize;
            if (count <= 2) count = 2;
            if (count > MostParticles) // not in retail
            {
                Tell($"an emitter of {count} particles at once, {MostParticles} are made");
                count = MostParticles;
            }
            Buffer = new EnbParticleBufferClass(this, count, color, opacity, size, rotation, orientationRandom, frame,
                blurTime, ScaleByInverse(accel, Million), maxAge, texture, shader, pingPong, renderMode, frameMode,
                lineProperties);
        }
        catch
        {
            FreeState();
            FreeFields();
            throw;
        }
    }

    /// <summary>The most particles of one emitter at once. The installed ones have 560 at most; a damaged rate, burst or life asked for arrays
    /// of gigabytes. Not in retail (senseless data does nothing).</summary>
    public const int MostParticles = 0x4000;

    /// <summary>The highest emission rate, one step a millisecond; the highest installed one is exactly this (as17_p1.w3d).</summary>
    public const float MostRate = 1000f;

    /// <summary>What is wrong with an emission rate, or null. A rate above 1000 becomes 1000: retail's step is 0 milliseconds then, and its loops
    /// never end (not in retail; senseless data is reported and never hangs). One that is not above 0 or not a number stays, for retail takes one
    /// step a second for it.</summary>
    public static string? RateFault(ref float rate)
    {
        if (!(rate > MostRate)) return null;
        string fault = FormattableString.Invariant($"an emission rate of {rate}, {MostRate} is taken");
        rate = MostRate;
        return fault;
    }

    internal static void Tell(string what)
        => EnbRetailReport.LogErrorMessage(0x00BDA908, 0x00B750D4, 0x00BDA908, 0, 0x00B750E0, System.Text.Encoding.ASCII.GetBytes(what));

    /// <summary>0097D620(source) (reached through Clone 0097DCA0, 0x100 bytes): the base copy 00941970; +0x8C..+0x98
    /// copied; the randomizers through their Clone (vt+0x14), null stays null; +0xA0..+0xD4 copied; +0xD8 / +0xD9 /
    /// +0xDA = 1; +0xDC / +0xE0 copied; +0xE4 = 0; strdup of +0xE8 / +0xEC; +0xF0 copied; +0xF1 / +0xF2 = 0; +0xF4,
    /// +0xFC, +0xFD copied; +0xF8 = the source buffer's Clone (vt+8), whose +0x214 then becomes this (00960D10).</summary>
    private EnbParticleEmitterClass(EnbParticleEmitterClass s) : base(s)
    {
        try
        {
            EmitRate = s.EmitRate;
            BurstSize = s.BurstSize;
            OneTimeBurstSize = s.OneTimeBurstSize;
            OneTimeBurst = s.OneTimeBurst;
            PosRand = s.PosRand?.Clone();
            BaseVel = s.BaseVel;
            VelRand = s.VelRand?.Clone();
            OutwardVel = s.OutwardVel;
            VelInheritFactor = s.VelInheritFactor;
            EmitRemain = s.EmitRemain;
            PrevQ = s.PrevQ;
            PrevOrig = s.PrevOrig;
            Active = true;
            FirstTime = true;
            BufferSceneNeeded = true;
            ParticlesLeft = s.ParticlesLeft;
            MaxParticles = s.MaxParticles;
            Complete = false;
            NameString = s.NameString;
            UserString = s.UserString;
            RemoveOnComplete = s.RemoveOnComplete;
            InScene = false;
            GroupId = 0;
            InitialRemain = s.InitialRemain;
            Buffer = null;
            Invisible = s.Invisible;
            BufferFollowsTransform = s.BufferFollowsTransform;
            Buffer = (EnbParticleBufferClass)s.Buffer!.Clone();
            Buffer.Emitter = this;
        }
        catch
        {
            FreeState();
            FreeFields();
            throw;
        }
    }

    /// <summary>Create_From_Definition 0097D910(definition) (cdecl): a texture only when the name +0x18 is not empty, from
    /// the asset manager's Get_Texture (vt+0x30)(name, 0, 0, 1); the shader 0x8441B (00414795) converted by 009957E0 from
    /// the struct +0x1B0, then 0093B3C0 when the manager's +0x4075 is set; the key copies vt+0x5C..vt+0x70;
    /// AllocateMemory(0x100) (null skips the construction) and 0097D180 with the rate (0097DBD0, +0x128), burst (0097DC40,
    /// +0x164), the Clone (vt+0x14) of +0x2D4 (0097DC80, not tested for null), the base velocity +0x144..+0x14C (0097DBE0),
    /// the Clone of +0x2D8 (0097DC90), outward +0x1A8 (0097DC50), inherit +0x1AC (0097DC60), the keys, the orientation
    /// random (vt+0x74), the acceleration +0x150..+0x158 (0097DC10), the lifetime +0x124 (0097DBC0), the start time +0x1E0
    /// (0097DC70), the texture, the shader, ftol(+0x12C), 0, 0, +0x1C0, +0x1C4, the line properties +0x208 and (+0x1E4 !=
    /// 0); the floats go through FLD / FSTP. The key copies freed; the emitter's Set_Name (vt+0x14) with the definition's
    /// name (+4); the texture's reference released.</summary>
    public static EnbParticleEmitterClass CreateFromDefinition(EnbParticleEmitterDefinition d)
    {
        EnbTextureClass? texture = null;
        string textureName = d.TextureFilename;
        if (textureName.Length != 0) texture = EnbW3DAssetManager.Instance!.GetTexture(textureName, 0, 0, true);
        uint shader = EnbW3DUtil.ConvertShader(d.Data.AsSpan(0x1B0, 0x10), 0x8441B);
        if (EnbMeshModelClass.AssetManagerCollapse) shader = EnbMeshModelClass.FogShader(shader);
        var color = d.GetColorKeyframes();
        var opacity = d.GetOpacityKeyframes();
        var size = d.GetSizeKeyframes();
        var rotation = d.GetRotationKeyframes();
        var frame = d.GetFrameKeyframes();
        var blurTime = d.GetBlurTimeKeyframes();
        var line = new EnbParticleLineProperties
        {
            Flags = d.LineFlags,
            SubdivisionLevel = d.LineSubdivisionLevel,
            NoiseAmplitude = d.LineNoiseAmplitude,
            MergeAbortFactor = d.LineMergeAbortFactor,
            TextureTileFactor = d.LineTextureTileFactor,
            UPerSec = d.LineUPerSec,
            VPerSec = d.LineVPerSec,
        };
        bool follows = d.Flag1E4;
        int maxParticles = (int)EnbX87.Ftol(d.MaxEmissions);
        float startTime = FldFstp(BitConverter.UInt32BitsToSingle(d.Value1E0));
        float lifetime = FldFstp(d.Lifetime);
        Vector3 accel = d.Acceleration;
        float orientationRandom = d.GetOrientationRandom();
        float inherit = FldFstp(d.VelocityInherit);
        float outward = FldFstp(d.OutwardVelocity);
        var velRand = d.VelocityRandomizer!.Clone();
        Vector3 baseVel = d.Velocity;
        var posRand = d.CreationVolume!.Clone();
        int burst = (int)d.BurstSize;
        float rate = FldFstp(d.EmissionRate);
        var emitter = new EnbParticleEmitterClass(rate, burst, posRand, baseVel, velRand, outward, inherit, color,
            opacity, size, rotation, orientationRandom, frame, blurTime, accel, lifetime, startTime, texture, shader,
            maxParticles, 0, false, (int)d.RenderMode, (int)d.FrameMode, line, follows);
        emitter.SetName(d.Name);
        texture?.ReleaseRef();
        return emitter;
    }

    /// <summary>0097EDE0 (thiscall, no argument): AllocateMemory(0x2DC) and the definition constructor 00914310 (a
    /// failed allocation returns null); with the buffer +0xF8: its texture 00963600 (with a reference), when set its
    /// name (+0x38) to vt+0x18 and the reference released; vt+0x10 / vt+0x14 the buffer's +0x9C / +0xA0; vt+0xC this
    /// emitter's Get_Name (vt+0x10); vt+0x1C FILD(+0xB4 unsigned) * 0.001f (00AEDC40); vt+0x48 FILD(+0xF4 unsigned) *
    /// 0.001f (00AE7E14); vt+0x20 1000.0f (00AE73B4) FDIVR FILD(+0x8C unsigned); vt+0x24 FILD(+0xE0); vt+0x28 the
    /// buffer's second colour key time (+0xFC[1]) * 0.001f when it has more than one (+0xF8 &gt; 1), else 0; vt+0x2C /
    /// vt+0x30 0; vt+0x34 +0xA0..+0xA8 * 1000.0f each; vt+0x38 the buffer's +0xA4..+0xAC * 1e6f (00B0289C) each; vt+0x3C
    /// +0x90; vt+0x40 +0xB0 * 1000.0f; vt+0x44 +0xB4 (FLD / FSTP); vt+0x50 the shader 00963690; vt+0x4C the byte +0xFD;
    /// vt+0x54 the Clone (vt+0x14) of +0x9C or null; vt+0x58 the Clone of +0xAC scaled (vt+0x10) by 1000.0f
    /// (0x447A0000), or null; vt+0x78..vt+0x8C the buffer's keys 00962AC0 / 00962CE0 / 00962E20 / 00962F60 (vt+0x84 with
    /// the buffer's +0x1C4 through FLD / FSTP) / 009630D0 / 00963210 (each key copy freed after); vt+0x98..vt+0xAC
    /// 00963390..00963430; vt+0xB0..vt+0xB8 00963450 / 00963470 / 00963490 (FSTP of the returned x87 value); vt+0xBC
    /// 009634B0.</summary>
    public EnbParticleEmitterDefinition ToDefinition()
    {
        var d = new EnbParticleEmitterDefinition();
        var b = Buffer!;
        var texture = b.GetTexture();
        if (texture is not null)
        {
            d.SetTextureFilename(texture.Name);
            texture.ReleaseRef();
        }
        d.SetRenderMode((uint)b.RenderMode);
        d.SetFrameMode((uint)b.FrameMode);
        d.SetName(GetName()!);
        d.SetLifetime(EnbX87.MulU32(b.MaxAge, Milli));
        d.SetValue1E0(BitConverter.SingleToUInt32Bits(EnbX87.MulU32((uint)InitialRemain, Milli)));
        d.SetEmissionRate(EnbX87.DivByU32(Thousand, (uint)EmitRate));
        d.SetMaxEmissions(MaxParticles);
        d.SetFadeTime(b.NumColorKeyFrames > 1 ? EnbX87.MulU32(b.ColorKeyFrameTimes[1], Milli) : 0f);
        d.SetGravity(0f);
        d.SetElasticity(0f);
        d.SetVelocity(new Vector3(BaseVel.X * Thousand, BaseVel.Y * Thousand, BaseVel.Z * Thousand));
        d.SetAcceleration(new Vector3(b.Accel.X * Million, b.Accel.Y * Million, b.Accel.Z * Million));
        d.SetBurstSize((uint)BurstSize);
        d.SetOutwardVelocity(OutwardVel * Thousand);
        d.SetVelocityInherit(FldFstp(VelInheritFactor));
        d.SetShader(b.GetShader());
        d.SetFlag1E4((byte)(BufferFollowsTransform ? 1 : 0));
        d.SetCreationVolume(PosRand?.Clone());
        EnbVector3Randomizer? velocity = null;
        if (VelRand is not null)
        {
            velocity = VelRand.Clone();
            velocity.Scale(Thousand);
        }
        d.SetVelocityRandomizer(velocity);
        d.SetColorKeyframes(b.GetColorKeyFrames());
        d.SetOpacityKeyframes(b.GetOpacityKeyFrames());
        d.SetSizeKeyframes(b.GetSizeKeyFrames());
        d.SetRotationKeyframes(b.GetRotationKeyFrames(), FldFstp(b.InitialOrientationRandom));
        d.SetFrameKeyframes(b.GetFrameKeyFrames());
        d.SetBlurTimeKeyframes(b.GetBlurTimeKeyFrames());
        d.SetLineMappingMode((int)b.GetLineTextureMappingMode());
        d.SetMergeIntersections((int)b.GetLineMergeIntersections());
        d.SetFreezeRandom((int)b.GetLineFreezeRandom());
        d.SetLineBit2((int)b.GetLineBit2());
        d.SetLineBit3((int)b.GetLineBit3());
        d.SetLineSubdivisionLevel(b.GetLineSubdivisionLevel());
        d.SetLineNoiseAmplitude(FldFstp(b.GetLineNoiseAmplitude()));
        d.SetLineMergeAbortFactor(FldFstp(b.GetLineMergeAbortFactor()));
        d.SetLineTextureTileFactor(FldFstp(b.GetLineTextureTileFactor()));
        var uv = b.GetLineUVOffsetRate();
        d.SetLineUVOffsetRate(uv.X, uv.Y);
        return d;
    }

    /// <summary>FLD then FSTP of a float: a signalling NaN comes back quiet.</summary>
    private static float FldFstp(float v) =>
        BitConverter.Int32BitsToSingle(EnbX87.FldFstp(BitConverter.SingleToInt32Bits(v)));

    /// <summary>0097D450(out, in, d): out = in * (1.0f (00AE7240) / d), each product rounded to float.</summary>
    private static Vector3 ScaleByInverse(Vector3 v, float d)
    {
        float f = One / d;
        return new Vector3(f * v.X, f * v.Y, f * v.Z);
    }

    /// <summary>The destructor body 0097D820 (vt+4 0097D600 adds the free): 00960CF0 on the buffer (its +0xBC = 1, its
    /// +0x214 = 0), the buffer's reference released; the two randomizers deleted (vt+0 (1)) and cleared; +0xE8 / +0xEC
    /// freed; then the RenderObjClass teardown.</summary>
    protected override void Destruct()
    {
        Buffer!.IsEmitterDead = true;
        Buffer.Emitter = null;
        Buffer.ReleaseRef();
        if (PosRand is not null)
        {
            PosRand.ScalarDeletingDestructor(1);
            PosRand = null;
        }
        if (VelRand is not null)
        {
            VelRand.ScalarDeletingDestructor(1);
            VelRand = null;
        }
        NameString = null;
        UserString = null;
        base.Destruct();
        FreeState();
    }

    /// <summary>vt+8 = 0097DCA0: the copy constructor 0097D620 on a new 0x100 block.</summary>
    public override EnbRenderObjClass Clone() => new EnbParticleEmitterClass(this);

    /// <summary>vt+0xC = 0097D480.</summary>
    public override int GetClassId() => 0xF;

    /// <summary>vt+0x10 = 0097D490: +0xE8.</summary>
    public override string? GetName() => NameString;

    /// <summary>vt+0x14 = 0097F350: the old +0xE8 freed, then strdup of the argument.</summary>
    public override void SetName(string? name) => NameString = name;

    /// <summary>vt+0x24 = 0097D4A0: empty (the buffer draws the particles).</summary>
    public override void Render(ref EnbRenderInfoClass rinfo) { }

    /// <summary>vt+0x2C On_Frame_Update 0097DEF0 (asm 0097DEF0..): while active, not complete and on the first frame:
    /// with +0xDA set it leaves when not in a scene (vt+0x1AC), else the buffer is added to this object's scene (its
    /// vt+0x34 with +0x7C); +0xDA = 0; the orientation (008D2710 after vt+0x4C) and the translation (FLD / FSTP) are
    /// stored; +0xD9 = 0. Then complete (vt+0x1A8), in a scene and +0xF0 -&gt; the scene's Register(this, 2).</summary>
    public override void OnFrameUpdate()
    {
        if (Active && !Complete && FirstTime)
        {
            if (BufferSceneNeeded)
            {
                if (!IsInScene()) return;
                Buffer!.AddToScene(Scene!);
                BufferSceneNeeded = false;
            }
            BufferSceneNeeded = false;
            StorePrevious();
            FirstTime = false;
        }
        if (IsComplete() && IsInScene() && RemoveOnComplete) Scene!.Register(this, 2);
    }

    /// <summary>vt+0x30 = 0097DCD0 (asm 0097DCD0..0097DD85), the start: +0xD8 = 1; the orientation and translation
    /// stored as in <see cref="OnFrameUpdate"/>; when complete, +0xE4 = 0 and +0xDC = +0xE0; ++(+0xF2) copied into the
    /// buffer's +0x2B4.</summary>
    public override void Restart()
    {
        Active = true;
        StorePrevious();
        if (Complete)
        {
            Complete = false;
            ParticlesLeft = MaxParticles;
        }
        GroupId++;
        Buffer!.Byte2B4 = GroupId;
    }

    /// <summary>vt+0x4C, 008D2710 on the matrix +0x1C (its quaternion copied by MOV into +0xBC..+0xC8), vt+0x4C again,
    /// then +0x28 / +0x38 / +0x48 through FLD / FSTP into +0xCC / +0xD0 / +0xD4.</summary>
    private void StorePrevious()
    {
        ValidateTransform();
        PrevQ = ExtractOrientation(Transform);
        ValidateTransform();
        PrevOrig = new Vector3(Fld(Transform.M14), Fld(Transform.M24), Fld(Transform.M34));
    }

    private static float Fld(float v) => BitConverter.Int32BitsToSingle(EnbX87.FldFstp(BitConverter.SingleToInt32Bits(v)));

    /// <summary>008D2710(out, matrix) (asm 008D2710..008D2846; 24-bit precision, every result rounded to float): trace
    /// t = (m11 + m00) + m22; above 0 (not NaN): s = sqrt(t + 1.0), w = s * 0.5, f = 0.5 / s, x = (m21 - m12) * f,
    /// y = (m02 - m20) * f, z = (m10 - m01) * f. Otherwise i = 1 when m11 &gt; m00, then 2 when m22 &gt; m_ii; j / k from
    /// 00BB7698; s = sqrt((m_ii - (m_kk + m_jj)) + 1.0); q_i = s * 0.5; f = 0.5 / s unless s is 0 or NaN (FCOM, TEST
    /// AH,0x40: then f = s); w = (m_kj - m_jk) * f, q_j = (m_ji + m_ij) * f, q_k = (m_ki + m_ik) * f.</summary>
    public static Quaternion ExtractOrientation(in EnbMatrix3D t)
    {
        ReadOnlySpan<float> m = [t.M11, t.M12, t.M13, t.M14, t.M21, t.M22, t.M23, t.M24, t.M31, t.M32, t.M33, t.M34];
        float trace = (m[5] + m[0]) + m[10];
        if (trace > 0f)
        {
            float s = MathF.Sqrt(trace + One);
            float w = s * Half;
            float f = Half / s;
            return new Quaternion((m[9] - m[6]) * f, (m[2] - m[8]) * f, (m[4] - m[1]) * f, w);
        }
        int i = m[5] > m[0] ? 1 : 0;
        if (m[10] > m[i * 5]) i = 2;
        int j = NextAxis[i], k = NextAxis[j];
        Span<float> q = stackalloc float[4];
        float r = MathF.Sqrt((m[i * 5] - (m[k * 5] + m[j * 5])) + One);
        q[i] = r * Half;
        float mul = r;
        if (!(r == 0f || float.IsNaN(r))) mul = Half / r;
        q[3] = (m[k * 4 + j] - m[j * 4 + k]) * mul;
        q[j] = (m[j * 4 + i] + m[i * 4 + j]) * mul;
        q[k] = (m[k * 4 + i] + m[i * 4 + k]) * mul;
        return new Quaternion(q[0], q[1], q[2], q[3]);
    }

    /// <summary>vt+0x50 = 0097DD90: the base 00941C20, then with +0xFD the buffer's vt+0x50.</summary>
    /// <summary>0097E2B0(&amp;v) (thiscall, RET 4): +0xA0..+0xA8 = each component times 0.001f (00AE7E14), each product
    /// rounded once (the stores in the order +0xA4, +0xA0, +0xA8 change nothing).</summary>
    public void SetBaseVelocity(Vector3 v)
    {
        float x = v.X * 0.001f;
        float y = v.Y * 0.001f;
        float z = v.Z * 0.001f;
        BaseVel = new Vector3(x, y, z);
    }

    public override void SetTransform(in EnbMatrix3D m)
    {
        base.SetTransform(m);
        if (BufferFollowsTransform) Buffer!.SetTransform(m);
    }

    /// <summary>vt+0x54 = 0097DDC0: the base 00941CF0, then with +0xFD the buffer's vt+0x54.</summary>
    public override void SetPosition(Vector3 p)
    {
        base.SetPosition(p);
        if (BufferFollowsTransform) Buffer!.SetPosition(p);
    }

    /// <summary>vt+0x58 = 0097DDF0(scene): the base 00942190, the scene's Register(this, 0); +0xD9 clear sets
    /// +0xD8 = 1; +0xF1 = 1 either way.</summary>
    public override void SetSceneField(IEnbSceneClass? scene)
    {
        SetSceneFieldBase(scene);
        scene!.Register(this, 0);
        if (!FirstTime) Active = true;
        InScene = true;
    }

    /// <summary>vt+0x5C = 0097DE40(scene): the scene's Unregister(this, 0), the base 009421A0, +0xD8 = 0, +0xF1 = 0.</summary>
    public override void ClearSceneField(IEnbSceneClass? scene)
    {
        scene!.Unregister(this, 0);
        ClearSceneFieldBase();
        Active = false;
        InScene = false;
    }

    /// <summary>vt+0xF8 = 0097D4B0: centre and radius 0.</summary>
    public override void GetObjectSphere(ref EnbSphereClass sphere)
    {
        sphere.Center = Vector3.Zero;
        sphere.Radius = 0f;
    }

    /// <summary>vt+0xFC = 0097D4D0: centre and extent 0.</summary>
    public override void GetObjectBox(ref EnbAABoxClass box)
    {
        box.Center = Vector3.Zero;
        box.Extent = Vector3.Zero;
    }

    /// <summary>vt+0x12C = 0097D5B0: the buffer's vt+0x12C when there is a buffer.</summary>
    public override void SetLodBias(float bias) => Buffer?.SetLodBias(bias);

    /// <summary>vt+0x164 = 0097DE70(s): the creation randomizer's Scale (vt+0x10) when set, the base velocity
    /// s * each, the velocity randomizer's Scale when set, +0xB0 = s * +0xB0, then the buffer's vt+0x164 (unchecked).</summary>
    public override void Scale(float scale)
    {
        PosRand?.Scale(scale);
        BaseVel = new Vector3(scale * BaseVel.X, scale * BaseVel.Y, scale * BaseVel.Z);
        VelRand?.Scale(scale);
        OutwardVel = scale * OutwardVel;
        Buffer!.Scale(scale);
    }

    /// <summary>vt+0x17C = 0097D520: 0x100 set when visible, cleared otherwise; then vt+0x1D0.</summary>
    public override void SetVisible(bool visible)
    {
        Bits = visible ? Bits | EnbRenderObjBits.Visible : Bits & ~EnbRenderObjBits.Visible;
        UpdateOnVisibility();
    }

    /// <summary>vt+0x184 = 0097D4F0: hidden clears 0x200, not hidden sets it; then vt+0x1D0.</summary>
    public override void SetHidden(bool hidden)
    {
        Bits = hidden ? Bits & ~EnbRenderObjBits.NotHidden : Bits | EnbRenderObjBits.NotHidden;
        UpdateOnVisibility();
    }

    /// <summary>vt+0x18C = 0097D550: the same on 0x400; then vt+0x1D0.</summary>
    public override void SetAnimationHidden(bool hidden)
    {
        Bits = hidden ? Bits & ~EnbRenderObjBits.NotAnimationHidden : Bits | EnbRenderObjBits.NotAnimationHidden;
        UpdateOnVisibility();
    }

    /// <summary>vt+0x194 = 0097D580: 0x800 set when non-zero, cleared otherwise; then vt+0x1D0.</summary>
    public override void SetForceVisible(bool forceVisible)
    {
        Bits = forceVisible ? Bits | EnbRenderObjBits.ForceVisible : Bits & ~EnbRenderObjBits.ForceVisible;
        UpdateOnVisibility();
    }

    /// <summary>vt+0x1A8 = 0097D5D0: +0xE4.</summary>
    public override bool IsComplete() => Complete;

    /// <summary>vt+0x1BC = 0097E4D0: the translation (00941E60: vt+0x4C, then FLD / FSTP) as the sphere centre with
    /// radius 0, again as the box centre with extent 0; Bits |= 0x2000.</summary>
    public override void UpdateCachedBoundingVolumes()
    {
        Sphere.Center = Translation();
        Sphere.Radius = 0f;
        Box.Center = Translation();
        Box.Extent = Vector3.Zero;
        Bits |= EnbRenderObjBits.BoundsValid;
    }

    /// <summary>00941E60: Validate_Transform (vt+0x4C), then +0x28 / +0x38 / +0x48 through FLD / FSTP.</summary>
    private Vector3 Translation()
    {
        ValidateTransform();
        return new Vector3(Fld(Transform.M14), Fld(Transform.M24), Fld(Transform.M34));
    }

    /// <summary>DAT_00C076D0 / D4 / D8: the inherited velocity 0097E530 computes once per call and 0097E810 adds to each
    /// particle (a process-wide static, as retail keeps it).</summary>
    public static Vector3 InheritedVelocity;

    /// <summary>The 0xC-byte slerp setup 008D24E0 fills: +0 sin(theta), +4 theta, +8 the second quaternion negated, +9
    /// linear (the two are within 0.001).</summary>
    public struct SlerpSetup
    {
        public float SinTheta;
        public float Theta;
        public bool Flip;
        public bool Linear;
    }

    private static uint Now() => EnbTextureMapperClass.ConstructionTime();

    private static uint Previous() => EnbW3DAssetManager.Instance?.Dx8?.PreviousTextureClock ?? 0;

    /// <summary>vt+0x1C4 = 0097E330, the emission (the profiler scope 009EA930 / 009EAA50 is not ported). +0xFD clear:
    /// not active or complete -&gt; just the orientation and translation stored (as <see cref="OnFrameUpdate"/> does);
    /// otherwise the new orientation (008D2710 after vt+0x4C) and translation (vt+0x4C, FLD / FSTP) go to 0097E530 and
    /// are then stored (MOV) at +0xBC..+0xD4. +0xFD set: active and not complete -&gt; 0097EB80.</summary>
    public void Emit()
    {
        if (!BufferFollowsTransform)
        {
            if (!Active || Complete)
            {
                StorePrevious();
                return;
            }
            ValidateTransform();
            var q = ExtractOrientation(Transform);
            ValidateTransform();
            var p = new Vector3(Fld(Transform.M14), Fld(Transform.M24), Fld(Transform.M34));
            EmitMoving(q, p);
            PrevQ = q;
            PrevOrig = p;
        }
        else if (Active && !Complete)
        {
            EmitStatic();
        }
    }

    /// <summary>The elapsed-time head both emission bodies share: elapsed = BFAE3C - BFAE40 (unsigned); above +0x8C * 100
    /// it becomes 1 when p = +0x8C * (buffer +0xC4 / gcd(buffer +0xC4, +0x90)) is not above 1, else elapsed % p (all
    /// unsigned, the products wrapping); +0xB8 += elapsed.</summary>
    private uint Elapsed()
    {
        uint elapsed = Now() - Previous();
        if ((uint)EmitRate * 100u < elapsed)
        {
            uint max = (uint)Buffer!.MaxNum;
            uint p = (uint)EmitRate * (max / Gcd(max, (uint)BurstSize));
            elapsed = p < 2u ? 1u : elapsed % p;
        }
        EmitRemain = (int)((uint)EmitRemain + elapsed);
        return elapsed;
    }

    /// <summary>009E5DD0(a, b): Euclid's gcd (the result in EAX; b = 0 gives a).</summary>
    public static uint Gcd(uint a, uint b)
    {
        while (b != 0)
        {
            uint r = a % b;
            a = b;
            b = r;
        }
        return a;
    }

    /// <summary>The per-step count both bodies share: +0x90, or +0x94 once while +0x98 is set (then cleared); with
    /// +0xDC above 0 (signed) the count is cut to it (+0xDC = 0) or taken off it, and +0xDC not above 0 sets +0xE4.</summary>
    private uint StepCount()
    {
        uint count = (uint)BurstSize;
        if (OneTimeBurst)
        {
            count = (uint)OneTimeBurstSize;
            OneTimeBurst = false;
        }
        if (ParticlesLeft > 0)
        {
            if ((uint)ParticlesLeft < count)
            {
                count = (uint)ParticlesLeft;
                ParticlesLeft = 0;
            }
            else
            {
                ParticlesLeft = (int)((uint)ParticlesLeft - count);
            }
            if (ParticlesLeft < 1) Complete = true;
        }
        return count;
    }

    /// <summary>0097E530(new orientation, new translation) (asm 0097E530..0097E80C, x87 order from the raw): the elapsed
    /// head; f = 1.0f / elapsed (FILD qword, FDIVR; 0 when nothing elapsed, where retail has infinity and every place becomes no number); t = 1.0f - (+0xB8 FILD * f); step = +0x8C FILD * f; the slerp
    /// setup 008D24E0(+0xBC, new); the inherited velocity: +0xB4 equal to 0 (or NaN) -&gt; 0, else k = f * +0xB4 and
    /// (new - old) * k per axis. While +0x8C &lt; +0xB8 (unsigned): +0xB8 -= +0x8C; t = step + t; q = 008D2580(+0xBC,
    /// new, t); the position ((new - old) * t) + old per axis; the stamp BFAE3C - +0xB8; the count; per particle the
    /// buffer's next queue slot (00960D40) filled by 0097E810; leave once complete.</summary>
    private void EmitMoving(Quaternion q, Vector3 p)
    {
        uint elapsed = Elapsed();
        float f = elapsed == 0 ? 0f : EnbX87.DivByU32(One, elapsed); // 0: not in retail; the particles are born where the emitter is now
        float t = One - EnbX87.MulU32((uint)EmitRemain, f);
        float step = EnbX87.MulU32((uint)EmitRate, f);
        var setup = SetupSlerp(PrevQ, q);
        if (VelInheritFactor == 0f || float.IsNaN(VelInheritFactor))
        {
            InheritedVelocity = Vector3.Zero;
        }
        else
        {
            float dy = p.Y - PrevOrig.Y;
            float dz = p.Z - PrevOrig.Z;
            float k = f * VelInheritFactor;
            InheritedVelocity = new Vector3((p.X - PrevOrig.X) * k, dy * k, dz * k);
        }
        while ((uint)EmitRate < (uint)EmitRemain)
        {
            EmitRemain = (int)((uint)EmitRemain - (uint)EmitRate);
            t = step + t;
            var r = Slerp(PrevQ, q, t, setup);
            float y = (p.Y - PrevOrig.Y) * t + PrevOrig.Y;
            float z = (p.Z - PrevOrig.Z) * t + PrevOrig.Z;
            float x = (p.X - PrevOrig.X) * t + PrevOrig.X;
            var pos = new Vector3(x, y, z);
            uint stamp = Now() - (uint)EmitRemain;
            for (uint n = StepCount(); n != 0; n--)
                InitializeMoving(Buffer!.NewParticleSlot(), stamp, r, pos);
            if (Complete) return;
        }
    }

    /// <summary>0097EB80 (+0xFD set): the elapsed head, then while +0x8C &lt; +0xB8: +0xB8 -= +0x8C, the stamp, the
    /// count and per particle 0097ECB0 on the next queue slot; it stops once complete.</summary>
    private void EmitStatic()
    {
        Elapsed();
        if ((uint)EmitRate < (uint)EmitRemain)
        {
            do
            {
                EmitRemain = (int)((uint)EmitRemain - (uint)EmitRate);
                uint stamp = Now() - (uint)EmitRemain;
                for (uint n = StepCount(); n != 0; n--)
                    InitializeStatic(Buffer!.NewParticleSlot(), stamp);
            } while (!Complete && (uint)EmitRate < (uint)EmitRemain);
        }
    }

    /// <summary>008D24E0(a, b, setup) (asm 008D24E0..008D2570): cos = ((a.w * b.w + a.z * b.z) + a.y * b.y) + a.x * b.x,
    /// stored as float; below 0 (or NaN, TEST DL,AH with DL = 1) it is negated and +8 = 1, else +8 = 0; 1.0f - cos below
    /// the double 0.001 (00AF3640; NaN included) -&gt; +9 = 1, theta = sin = 0; else +9 = 0, theta = the CRT acos 00A26B20
    /// (FST float) and sin = FSIN of the stored theta (FSTP float).</summary>
    public static SlerpSetup SetupSlerp(Quaternion a, Quaternion b)
    {
        var s = new SlerpSetup();
        float cos = ((a.W * b.W + a.Z * b.Z) + a.Y * b.Y) + a.X * b.X;
        if (cos < 0f || float.IsNaN(cos))
        {
            cos = -cos;
            s.Flip = true;
        }
        if (!((double)(One - cos) >= 0.001))
        {
            s.Linear = true;
            s.Theta = 0f;
            s.SinTheta = 0f;
            return s;
        }
        s.Theta = (float)EnbX87.CrtAcos(cos);
        s.SinTheta = (float)Math.Sin(s.Theta);
        return s;
    }

    /// <summary>008D2580(out, a, b, t, setup) (asm 008D2580..008D264A): linear -&gt; sa = 1.0f - t, sb = t; else f = 1.0f /
    /// theta, sa = FSIN(theta - t * theta) (stored float) * f, sb = FSIN(t * theta) (stored float) * f; +8 negates sb;
    /// out = sa * a + sb * b per component. FSIN is not affected by precision control: Math.Sin stands for it.</summary>
    public static Quaternion Slerp(Quaternion a, Quaternion b, float t, in SlerpSetup s)
    {
        float sa, sb;
        if (!s.Linear)
        {
            float f = One / s.Theta;
            float arg = s.Theta - t * s.Theta;
            sa = (float)Math.Sin(arg) * f;
            float arg2 = t * s.Theta;
            sb = (float)Math.Sin(arg2) * f;
        }
        else
        {
            sa = One - t;
            sb = t;
        }
        if (s.Flip) sb = -sb;
        return new Quaternion(sa * a.X + sb * b.X, sa * a.Y + sb * b.Y, sa * a.Z + sb * b.Z, sa * a.W + sb * b.W);
    }

    /// <summary>The rotation of v by q (q v q*) as 0097E810 runs it twice: a = (v.z * q.y - v.y * q.z) + v.x * q.w,
    /// b = v.y * q.w - (v.z * q.x - v.x * q.z), c = (v.y * q.x - v.x * q.y) + v.z * q.w, d = -((v.x * q.x + v.y * q.y)
    /// + v.z * q.z), n = -q; x = ((n.z * b - n.y * c) + n.x * d) + a * q.w, y = (n.y * d + b * q.w) - (n.z * a - n.x *
    /// c), z = ((a * n.y - n.x * b) + n.z * d) + c * q.w (asm 0097E851..0097E958 and 0097EA65..0097EB5D).</summary>
    public static Vector3 Rotate(Vector3 v, Quaternion q)
    {
        float a = (v.Z * q.Y - v.Y * q.Z) + v.X * q.W;
        float b = v.Y * q.W - (v.Z * q.X - v.X * q.Z);
        float c = (v.Y * q.X - v.X * q.Y) + v.Z * q.W;
        float d = -((v.X * q.X + v.Y * q.Y) + v.Z * q.Z);
        float nx = -q.X, ny = -q.Y, nz = -q.Z;
        float x = ((nz * b - ny * c) + nx * d) + a * q.W;
        float y = (ny * d + b * q.W) - (nz * a - nx * c);
        float z = ((a * ny - nx * b) + nz * d) + c * q.W;
        return new Vector3(x, y, z);
    }

    /// <summary>The outward push both initializers share: with +0xB0 not 0 (nor NaN), len = ((y * y) + (z * z)) + (x *
    /// x) for 0097E810 or ((x * x) + (y * y)) + (z * z) for 0097ECB0 (as each asm sums); len 0 (or NaN) gives (+0xB0, 0,
    /// 0), else k = 00447C40(len) * +0xB0 and (x * k, y * k, z * k); added to the velocity.</summary>
    private Vector3 Outward(Vector3 p, Vector3 v, bool yzx)
    {
        if (OutwardVel == 0f || float.IsNaN(OutwardVel)) return v;
        float len = yzx ? (p.Y * p.Y + p.Z * p.Z) + p.X * p.X : (p.X * p.X + p.Y * p.Y) + p.Z * p.Z;
        float ox, oy, oz;
        if (len == 0f || float.IsNaN(len))
        {
            ox = OutwardVel;
            oy = 0f;
            oz = 0f;
        }
        else
        {
            float k = EnbCollisionMath.InvSqrt(len) * OutwardVel;
            ox = p.X * k;
            oy = p.Y * k;
            oz = p.Z * k;
        }
        return new Vector3(v.X + ox, v.Y + oy, v.Z + oz);
    }

    /// <summary>0097E810(slot, stamp, orientation, position) (asm 0097E810..0097EB6F): +0x18 = the stamp; the creation
    /// randomizer's Get_Vector (vt+8) or 0, rotated by the orientation plus the position, to +0..+8; the velocity
    /// randomizer's vector or 0 plus the outward push (from the unrotated creation vector) plus +0xA0..+0xA8, rotated,
    /// plus <see cref="InheritedVelocity"/>, to +0xC..+0x14; +0x1C = +0xF2.</summary>
    private void InitializeMoving(int slot, uint stamp, Quaternion q, Vector3 p)
    {
        var e = Buffer!.NewParticleQueue;
        BitConverter.TryWriteBytes(e.AsSpan(slot + 0x18), stamp);
        var c = Vector3.Zero;
        PosRand?.GetVector(ref c);
        var r = Rotate(c, q);
        WriteVector(e, slot, new Vector3(r.X + p.X, r.Y + p.Y, r.Z + p.Z));
        var v = Vector3.Zero;
        VelRand?.GetVector(ref v);
        v = Outward(c, v, true);
        v = new Vector3(v.X + BaseVel.X, v.Y + BaseVel.Y, v.Z + BaseVel.Z);
        var rv = Rotate(v, q);
        var g = InheritedVelocity;
        WriteVector(e, slot + 0xC, new Vector3(rv.X + g.X, rv.Y + g.Y, rv.Z + g.Z));
        e[slot + 0x1C] = GroupId;
    }

    /// <summary>0097ECB0(slot, stamp) (asm 0097ECB0..0097EDDB): +0x18 = the stamp; the creation vector or 0 to +0..+8;
    /// the velocity vector or 0, the outward push, then +0xA0..+0xA8 added, to +0xC..+0x14; +0x1C = +0xF2.</summary>
    private void InitializeStatic(int slot, uint stamp)
    {
        var e = Buffer!.NewParticleQueue;
        BitConverter.TryWriteBytes(e.AsSpan(slot + 0x18), stamp);
        var c = Vector3.Zero;
        PosRand?.GetVector(ref c);
        WriteVector(e, slot, c);
        var v = Vector3.Zero;
        VelRand?.GetVector(ref v);
        v = Outward(c, v, false);
        WriteVector(e, slot + 0xC, new Vector3(BaseVel.X + v.X, BaseVel.Y + v.Y, BaseVel.Z + v.Z));
        e[slot + 0x1C] = GroupId;
    }

    private static void WriteVector(EnbNext.RetailMath.EnbHeapArray<byte> e, int at, Vector3 v)
    {
        BitConverter.TryWriteBytes(e.AsSpan(at), v.X);
        BitConverter.TryWriteBytes(e.AsSpan(at + 4), v.Y);
        BitConverter.TryWriteBytes(e.AsSpan(at + 8), v.Z);
    }

    /// <summary>vt+0x1C8 = 0097D5E0: 0.</summary>
    public int GetUserType() => 0;

    /// <summary>vt+0x1CC = 0097D5F0: 0 (no string).</summary>
    public string? GetUserString() => null;

    /// <summary>vt+0x1D0 = 0097F390: not hidden at all (vt+0x174), not invisible (+0xFC), not active and +0xF1 set -&gt;
    /// the start body of <see cref="Restart"/> inline. Otherwise, when hidden or invisible while active, +0xD8 = 0.</summary>
    public void UpdateOnVisibility()
    {
        if (IsNotHiddenAtAll() && !Invisible && !Active && InScene)
        {
            Restart();
            return;
        }
        if ((!IsNotHiddenAtAll() || Invisible) && Active) Active = false;
    }
}
