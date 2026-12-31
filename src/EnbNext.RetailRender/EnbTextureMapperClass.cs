using System.Numerics;

namespace EnbNext.RetailRender;

/// <summary>TextureMapperClass (base vtable 00B10EAC, 0xC bytes): a vertex material stage's texture-coordinate transform.
/// Slots: +0x0C Clone, +0x10 IsTimeVariant, +0x14 Apply(texCoordIndex), +0x18 Reset, +0x1C NeedsNormals, +0x20 the
/// matrix (base: pure 009CCD10).</summary>
/// vt+4 009306C0 (the base) and 0045D790 over 0045D7C0 (the environment mappers) only restore the base vtable: no
/// destructor body.
public abstract class EnbTextureMapperClass : EnbRefCountClass
{
    private static int _nextId;

    /// <summary>+0x08: the stage, clamped to 1 by the constructor (unsigned); 0xFFFFFFF2 / 0xFFFFFFF3 / 0xF0 would select
    /// the view, projection and world transforms in Apply.</summary>
    public uint Stage;
    /// <summary>What 0092ED00 hashes for this mapper. Retail hashes the mapper's pointer; the port hashes a 32-bit id taken
    /// from a process counter at construction, so distinct mappers never share a value, as distinct pointers do not.</summary>
    public readonly uint Id = unchecked((uint)Interlocked.Increment(ref _nextId));

    /// <summary>00932150(stage): reference 1, +8 = stage, 1 when stage is above 1 (unsigned).</summary>
    protected EnbTextureMapperClass(uint stage)
    {
        Stage = stage > 1 ? 1 : stage;
    }

    /// <summary>A copy constructor's base part: reference 1 and the source's stage as it is (no clamp).</summary>
    protected EnbTextureMapperClass(EnbTextureMapperClass source)
    {
        Stage = source.Stage;
    }

    /// <summary>vt+8 Mapper_ID: the base's 009306B0 (vtable 00B10EAC) returns 0.</summary>
    public virtual int GetMapperId() => 0;

    /// <summary>vt+0x0C: a new mapper of the same kind and state.</summary>
    public abstract EnbTextureMapperClass Clone();

    /// <summary>vt+0x10.</summary>
    public virtual bool IsTimeVariant() => false;

    /// <summary>vt+0x14 = 009322F0 (Apply) unless overridden: the matrix (vt+0x20), its transform target by
    /// stage, then TSS 0x0B TEXCOORDINDEX = texCoordIndex and TSS 0x18 TEXTURETRANSFORMFLAGS = 2 (COUNT2), each through
    /// the stage cache 00BFEFF8 + stage*0x80.</summary>
    public virtual void Apply(EnbDX8Wrapper dx8, int texCoordIndex)
    {
        SetTextureTransform(dx8, Stage, ComputeTextureMatrix(dx8));
        dx8.SetStageStateCached((int)Stage, 0x0B, (uint)texCoordIndex);
        dx8.SetStageStateCached((int)Stage, 0x18, 2);
    }

    /// <summary>vt+0x18 (base: 00412CF6 -> 0045D6F0, empty).</summary>
    public virtual void Reset(uint now) { }

    /// <summary>vt+0x1C (base: 009305B0, false).</summary>
    public virtual bool NeedsNormals() => false;

    /// <summary>vt+0x20: the 4x4 texture matrix as built, element i at [i / 4, i % 4]. The time-variant mappers read
    /// DAT_00BFAE3C, the WW3D sync time in ms, as the wrapper's TextureClock.</summary>
    public abstract Matrix4x4 ComputeTextureMatrix(EnbDX8Wrapper dx8);

    /// <summary>The transform part of 009322F0 / 00934FB0 / 009348B0: the matrix transposed to stage 0xFFFFFFF2 the view
    /// cache 00BFFE8C (dirty &amp; ~0x80000 | 2), 0xFFFFFFF3 the projection (C00630 = C005B0 = 0, device SetTransform(3),
    /// call count + 1), 0xF0 the world cache 00BFFE4C (dirty &amp; ~0x40000 | 1), else C00678 + 1 and the device
    /// SetTransform(0x10 + stage) (D3DTS_TEXTURE0 + stage), call count + 1: the cached SetTransform 00511E00 does each of
    /// these for its state.</summary>
    protected static void SetTextureTransform(EnbDX8Wrapper dx8, uint stage, in Matrix4x4 m)
    {
        uint state = stage switch { 0xFFFFFFF2u => 2u, 0xFFFFFFF3u => 3u, 0xF0u => 0x100u, _ => unchecked(stage + 0x10u) };
        dx8.SetTransformCached(state, m);
    }

    /// <summary>The sync time a mapper constructor stamps: DAT_00BFAE3C, which the port keeps on the wrapper
    /// (TextureClock), reached through the asset manager DAT_00BFAEE0; 0 without one, as BFAE3C reads before the first
    /// frame.</summary>
    public static uint ConstructionTime() => EnbW3DAssetManager.Instance?.Dx8?.TextureClock ?? 0;
}

/// <summary>The attr byte 1 mapper (0x10000; base ctor then vtable 00AE7FD8): clone 0040635C -> 0045D730, Apply
/// 00934FB0, IsTimeVariant 00404FED (false), Reset 00412CF6 (empty), NeedsNormals 00405632 -> 0045D770 (true), matrix
/// 00935660.</summary>
public sealed class EnbEnvironmentMapperClass : EnbTextureMapperClass
{
    /// <summary>vt+8 Mapper_ID 0045D710 (thunk 00407FB8) (vtable 00AE7FD8): 3.</summary>
    public override int GetMapperId() => 3;

    /// <summary>00932150(stage), vtable 00AE7FD8.</summary>
    public EnbEnvironmentMapperClass(uint stage) : base(stage) { }

    private EnbEnvironmentMapperClass(EnbEnvironmentMapperClass source) : base(source) { }

    /// <summary>0045D730: a 0xC object with the source's stage.</summary>
    public override EnbTextureMapperClass Clone() => new EnbEnvironmentMapperClass(this);

    /// <summary>00934FB0: 009322F0's transform part, then TSS 0x0B = 0x30000 (CAMERASPACEREFLECTIONVECTOR, not the
    /// argument) and TSS 0x18 = 2.</summary>
    public override void Apply(EnbDX8Wrapper dx8, int texCoordIndex)
    {
        SetTextureTransform(dx8, Stage, ComputeTextureMatrix(dx8));
        dx8.SetStageStateCached((int)Stage, 0x0B, 0x30000);
        dx8.SetStageStateCached((int)Stage, 0x18, 2);
    }

    public override bool NeedsNormals() => true;

    /// <summary>00935660: m0 = m3 = m5 = m7 = 0.5, m10 = m15 = 1, the rest 0.</summary>
    public override Matrix4x4 ComputeTextureMatrix(EnbDX8Wrapper dx8) => HalfBias;

    internal static readonly Matrix4x4 HalfBias = new(0.5f, 0, 0, 0.5f, 0, 0.5f, 0, 0.5f, 0, 0, 1f, 0, 0, 0, 0, 1f);
}

/// <summary>The attr byte 2 mapper (0x20000; base ctor then vtable 00B10E70): clone 009305F0, Apply 009348B0,
/// IsTimeVariant 00404FED (false), Reset 00412CF6 (empty), NeedsNormals 00930620 (true), matrix 00934F60.</summary>
public sealed class EnbClassicEnvironmentMapperClass : EnbTextureMapperClass
{
    /// <summary>vt+8 Mapper_ID 009305E0 (vtable 00B10E70): 2.</summary>
    public override int GetMapperId() => 2;

    /// <summary>00932150(stage), vtable 00B10E70.</summary>
    public EnbClassicEnvironmentMapperClass(uint stage) : base(stage) { }

    private EnbClassicEnvironmentMapperClass(EnbClassicEnvironmentMapperClass source) : base(source) { }

    /// <summary>009305F0: a 0xC object with the source's stage.</summary>
    public override EnbTextureMapperClass Clone() => new EnbClassicEnvironmentMapperClass(this);

    /// <summary>009348B0: 009322F0's transform part, then TSS 0x0B = 0x10000 (CAMERASPACENORMAL, not the argument) and
    /// TSS 0x18 = 2.</summary>
    public override void Apply(EnbDX8Wrapper dx8, int texCoordIndex)
    {
        SetTextureTransform(dx8, Stage, ComputeTextureMatrix(dx8));
        dx8.SetStageStateCached((int)Stage, 0x0B, 0x10000);
        dx8.SetStageStateCached((int)Stage, 0x18, 2);
    }

    public override bool NeedsNormals() => true;

    /// <summary>00934F60: the same matrix as 00935660 (0.5 scale, 0.5 in m3 / m7).</summary>
    public override Matrix4x4 ComputeTextureMatrix(EnbDX8Wrapper dx8) => EnbEnvironmentMapperClass.HalfBias;
}

/// <summary>The Scale mapper base (vtable 00B10F00, 0x14 bytes): +0x0C UScale, +0x10 VScale; clone 009321D0, Apply
/// 009322F0, IsTimeVariant 00404FED (false), Reset 00412CF6 (empty), NeedsNormals 009305B0 (false), matrix 00932990.
/// The animated mappers start from it.</summary>
public class EnbScaleTextureMapperClass : EnbTextureMapperClass
{
    /// <summary>vt+8 Mapper_ID 009321C0 (vtable 00B10F00): 8.</summary>
    public override int GetMapperId() => 8;

    /// <summary>+0x0C.</summary>
    public float UScale;
    /// <summary>+0x10.</summary>
    public float VScale;

    /// <summary>The Scale part of the derived constructors: 00932150(stage), vtable 00B10F00, UScale = 009CA770("UScale"
    /// 00BBAF60, 1.0), VScale = 009CA770("VScale" 00BBAF58, 1.0).</summary>
    public EnbScaleTextureMapperClass(EnbMapperArgs args, uint stage) : base(stage)
    {
        UScale = args.GetFloat("UScale"u8, 1f);
        VScale = args.GetFloat("VScale"u8, 1f);
    }

    /// <summary>00932180(scale, stage) (RET 8), and the Scale part of 009329F0: 00932150(stage), +0xC / +0x10 = the given scale.</summary>
    public EnbScaleTextureMapperClass(Vector2 scale, uint stage) : base(stage)
    {
        UScale = scale.X;
        VScale = scale.Y;
    }

    /// <summary>A copy constructor's Scale part: the stage, UScale and VScale.</summary>
    protected EnbScaleTextureMapperClass(EnbScaleTextureMapperClass source) : base(source)
    {
        UScale = source.UScale;
        VScale = source.VScale;
    }

    /// <summary>009321D0: a 0x14 object with the source's stage and scales.</summary>
    public override EnbTextureMapperClass Clone() => new EnbScaleTextureMapperClass(this);

    /// <summary>00932990: the identity with m0 = UScale and m5 = VScale.</summary>
    public override Matrix4x4 ComputeTextureMatrix(EnbDX8Wrapper dx8)
    {
        var m = Matrix4x4.Identity;
        m.M11 = UScale;
        m.M22 = VScale;
        return m;
    }
}
