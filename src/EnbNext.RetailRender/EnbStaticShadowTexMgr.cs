using System.Numerics;

namespace EnbNext.RetailRender;

/// <summary>One slot of the static shadow texture cache (0x18 bytes; constructor 00491680 through thunk 00418BCE, destructor
/// 00491830 through thunk 0040EF61): +0x00 the object type id (the shadow source's vt+0x10 0045DC60: its render object),
/// +0x04..+0x10 the orientation quaternion (x, y, z, w), +0x14 the texture (counted).</summary>
public struct EnbStaticShadowTexEntry
{
    /// <summary>+0x00.</summary>
    public EnbRenderObjClass? TypeId;
    /// <summary>+0x04..+0x10.</summary>
    public Quaternion Orientation;
    /// <summary>+0x14 (counted).</summary>
    public EnbTextureClass? Texture;

    /// <summary>00491680: +0x00..+0x0C = 0, +0x10 = 1.0f, +0x14 = 0.</summary>
    public static EnbStaticShadowTexEntry Construct() => new()
    {
        TypeId = null,
        Orientation = new Quaternion(0f, 0f, 0f, 1f),
        Texture = null,
    };

    /// <summary>00491830: the texture (+0x14) released when set, then +0x14 = 0.</summary>
    public void Destroy()
    {
        Texture?.ReleaseRef();
        Texture = null;
    }
}

/// <summary>The cache's DynamicVectorClass of <see cref="EnbStaticShadowTexEntry"/> (0x18 at the manager's +8; vtable
/// 00AEA698: vt+0 00494D50 the scalar deleting destructor, vt+4 00494680 operator==, vt+8 00494AF0 Resize, vt+0xC 00494430
/// Clear; VectorClass constructor 004949D0): +0x04 the data, +0x08 the capacity, +0x0C IsValid, +0x0D IsAllocated, +0x10
/// the active count, +0x14 the growth step (10).</summary>
public sealed class EnbStaticShadowTexVector
{
    /// <summary>+0x04.</summary>
    public EnbStaticShadowTexEntry[]? Data;
    /// <summary>+0x08.</summary>
    public int Capacity;
    /// <summary>+0x0C.</summary>
    public bool IsValid;
    /// <summary>+0x0D: the data block is the vector's own (destroyed and freed by Clear / Resize / the destructor).</summary>
    public bool IsAllocated;
    /// <summary>+0x10.</summary>
    public int ActiveCount;
    /// <summary>+0x14.</summary>
    public int GrowthStep;

    /// <summary>004949D0(0, null) then the DynamicVectorClass part, as 00491860 and the inline block of 00493620 run it:
    /// +0x04 = 0, +0x08 = 0, +0x0C = 1, +0x0D = 0; +0x14 = 10, +0x10 = 0.</summary>
    public EnbStaticShadowTexVector()
    {
        Data = null;
        Capacity = 0;
        IsValid = true;
        IsAllocated = false;
        GrowthStep = 10;
        ActiveCount = 0;
    }

    // The 'eh vector destructor iterator' 00A26564(block, 0x18, the block's count, 00491830): every slot of the block,
    // last to first; then the block is freed.
    private static void DestroyBlock(EnbStaticShadowTexEntry[] block)
    {
        for (int i = block.Length - 1; i >= 0; i--) block[i].Destroy();
    }

    /// <summary>vt+0xC 00494430 Clear: +0x10 = 0; with data the vector owns, every slot destroyed (00491830) and the block
    /// freed, +0x04 = 0; +0x0D = 0; +0x08 = 0.</summary>
    public void Clear()
    {
        ActiveCount = 0;
        if (Data is not null && IsAllocated)
        {
            DestroyBlock(Data);
            Data = null;
        }
        IsAllocated = false;
        Capacity = 0;
    }

    /// <summary>vt+8 00494AF0(n, null): VectorClass Resize 004946B0, then the active count cut to the capacity.
    /// 004946B0(n, null): n 0 -&gt; vt+0xC (Clear), true. Else +0x0C = 0; a new block of n slots, each constructed by
    /// 00491680; +0x0C = 1; with old data its first min(n, capacity) slots copied (type id and orientation, the texture
    /// referenced and the new slot's old texture released), and when the vector owned the old block, every old slot
    /// destroyed (00491830) and the block freed; +0x04 = the new block, +0x08 = n, +0x0D = 1. True.</summary>
    public bool Resize(int n)
    {
        if (n == 0)
        {
            Clear();
        }
        else
        {
            IsValid = false;
            var block = new EnbStaticShadowTexEntry[n];
            for (int i = 0; i < n; i++) block[i] = EnbStaticShadowTexEntry.Construct();
            IsValid = true;
            if (Data is not null)
            {
                int keep = Capacity;
                if (n < keep) keep = n;
                for (int i = 0; i < keep; i++)
                {
                    ref var src = ref Data[i];
                    ref var dst = ref block[i];
                    dst.TypeId = src.TypeId;
                    dst.Orientation = src.Orientation;
                    src.Texture?.AddRef();
                    dst.Texture?.ReleaseRef();
                    dst.Texture = src.Texture;
                }
                if (IsAllocated)
                {
                    DestroyBlock(Data);
                    Data = null;
                }
            }
            Data = block;
            Capacity = n;
            IsAllocated = true;
        }
        if (Capacity < ActiveCount) ActiveCount = Capacity;
        return true;
    }

    /// <summary>00494B40 Add(entry): full (count &gt;= capacity): without an own block and with a capacity, or with a
    /// growth step not above 0, or when vt+8(capacity + step, 0) fails: false. Then slot [count++] gets the type id and the
    /// orientation, the entry's texture referenced, the slot's old texture released, the texture stored; true.</summary>
    public bool Add(in EnbStaticShadowTexEntry entry)
    {
        if (ActiveCount >= Capacity)
        {
            if (!IsAllocated && Capacity != 0) return false;
            if (GrowthStep <= 0) return false;
            if (!Resize(Capacity + GrowthStep)) return false;
        }
        ref var slot = ref Data![ActiveCount++];
        slot.TypeId = entry.TypeId;
        slot.Orientation = entry.Orientation;
        entry.Texture?.AddRef();
        slot.Texture?.ReleaseRef();
        slot.Texture = entry.Texture;
        return true;
    }

    /// <summary>The destructor 00494D80 as the manager's destructor 00491910 inlines it: with data the vector owns, every
    /// slot destroyed and the block freed, +0x04 = 0; +0x0D = 0; +0x08 = 0 (the active count is left).</summary>
    public void Destruct()
    {
        if (Data is not null && IsAllocated)
        {
            DestroyBlock(Data);
            Data = null;
        }
        IsAllocated = false;
        Capacity = 0;
    }
}

/// <summary>StaticShadowTexMgr (0x20, vtable 00AEA68C: vt+0 0045CC10, vt+4 004918E0 over 00491910; constructor 00491860
/// through thunk 00406E1F, the same block inline in 00493620): +0x04 the reference count, +0x08 the cache vector
/// (<see cref="EnbStaticShadowTexVector"/>). The texture projector manager keeps it at +0x1C.</summary>
public sealed class EnbStaticShadowTexMgr : EnbRefCountClass
{
    /// <summary>+0x08..+0x1F.</summary>
    public readonly EnbStaticShadowTexVector Shadows = new();

    /// <summary>00BE34D4: the CRT initializer 00491660 stores (float)FCOS(the double at 00AEA680, 0x3FB6571855555555,
    /// 5 degrees in radians): 0x3F7F069E.</summary>
    public static readonly float MatchCosine = (float)Math.Cos(BitConverter.Int64BitsToDouble(0x3FB6571855555555L));

    /// <summary>The cache test 004919B0 and the inline walk in 00493620 share (asm order): with q = (x, y, z, w) and the
    /// slot's (ex, ey, ez, ew), (w * ew) - (((-x * ex) + (-y * ey)) + (-z * ez)), each step a float; a match is a slot of
    /// the same type id whose value is above <see cref="MatchCosine"/> (FCOMP, TEST AH,0x41: NaN never matches).</summary>
    internal static bool Matches(in EnbStaticShadowTexEntry slot, EnbRenderObjClass? typeId, Quaternion q)
    {
        float nx = -q.X, ny = -q.Y, nz = -q.Z, w = q.W;
        float a = w * slot.Orientation.W;
        float b = nx * slot.Orientation.X;
        float c = ny * slot.Orientation.Y;
        float bc = b + c;
        float d = nz * slot.Orientation.Z;
        float sum = bc + d;
        float dot = a - sum;
        if (!ReferenceEquals(slot.TypeId, typeId)) return false;
        return dot > MatchCosine;
    }

    /// <summary>004919B0 Peek_Shadow_Texture(type id, orientation) (thiscall, RET 8): the first slot below the active
    /// count that matches (<see cref="Matches"/>) gives its texture (+0x14, not referenced; may be null); none gives
    /// null.</summary>
    public EnbTextureClass? PeekShadowTexture(EnbRenderObjClass? typeId, Quaternion orientation)
    {
        for (int i = 0; i < Shadows.ActiveCount; i++)
            if (Matches(Shadows.Data![i], typeId, orientation)) return Shadows.Data[i].Texture;
        return null;
    }

    /// <summary>vt+4 004918E0 over 00491910: the vector's destructor (<see cref="EnbStaticShadowTexVector.Destruct"/>).</summary>
    protected override void Destruct() => Shadows.Destruct();
}
