using System.Numerics;
using System.Runtime.CompilerServices;
using EnbNext.RetailMath;

namespace EnbNext.RetailRender;

/// <summary>One light of a LightEnvironmentClass (0x28 bytes): +0x00 the direction to the light, +0x0C the ambient,
/// +0x18 the diffuse, +0x24 the folded byte (the diffuse went into the ambient).</summary>
public struct EnbLightEnvironmentEntry
{
    /// <summary>+0x00</summary>
    public Vector3 Direction;
    /// <summary>+0x0C</summary>
    public Vector3 Ambient;
    /// <summary>+0x18</summary>
    public Vector3 Diffuse;
    /// <summary>+0x24</summary>
    public bool Folded;
}

/// <summary>One view-space light of a LightEnvironmentClass (0x18 bytes): +0x00 the direction in view space, +0x0C the
/// diffuse.</summary>
public struct EnbLightEnvironmentViewEntry
{
    /// <summary>+0x00</summary>
    public Vector3 Direction;
    /// <summary>+0x0C</summary>
    public Vector3 Diffuse;
}

/// <summary>The four entries at +0x10 (stride 0x28), inline as retail keeps them.</summary>
[InlineArray(4)]
public struct EnbLightEnvironmentEntries
{
    private EnbLightEnvironmentEntry _e0;
}

/// <summary>The four view entries at +0xBC (stride 0x18), inline as retail keeps them.</summary>
[InlineArray(4)]
public struct EnbLightEnvironmentViewEntries
{
    private EnbLightEnvironmentViewEntry _e0;
}

/// <summary>LightEnvironmentClass (0x148 bytes, built by 00761C80 with AllocateMemory(0x148) and the constructor
/// 009853B0): +0x00 the entry count, +0x04 the object position, +0x10 four entries (0x28 each, the strongest diffuse
/// first), +0xB0 the summed ambient, +0xBC four view-space entries (0x18 each), +0x11C the fill light entry, +0x144 the
/// fill intensity. This is the pointer to one on the retail heap: an assignment copies the pointer, <c>default</c> is null, and as in
/// retail nothing counts it: the lit scene that made it frees it (<see cref="Free"/>), and a mesh or the wrapper that still has the
/// pointer gets a new one before it looks again.</summary>
public readonly unsafe struct EnbLightEnvironmentClass : IEquatable<EnbLightEnvironmentClass>
{
    /// <summary>The object of 009853B0.</summary>
    private struct Block
    {
        public int Count;                              // +0x00
        public Vector3 ObjectPosition;                 // +0x04
        public EnbLightEnvironmentEntries Entries;     // +0x10
        public Vector3 Ambient;                        // +0xB0
        public EnbLightEnvironmentViewEntries ViewEntries; // +0xBC
        public EnbLightEnvironmentEntry FillLight;     // +0x11C
        public float FillIntensity;                    // +0x144
    }

    private readonly Block* _block;

    /// <summary>00C0B744: the fold limit 00984F60 compares the squared diffuse with (FILD). A bss dword that nothing
    /// writes (refs: only the read at 00985174), so 0.</summary>
    private const int FoldLimit = 0;
    /// <summary>00B12F50: the share of a folded diffuse added to the ambient.</summary>
    private const float FoldShare = 1f;
    /// <summary>00B12F54: the fill light's hue offset.</summary>
    private const float HueOffset = 180f;
    /// <summary>00AEA674</summary>
    private const float Sixtieth = 0.016666668f;

    /// <summary>+0x00</summary>
    public ref int Count => ref _block->Count;
    /// <summary>+0x04</summary>
    public ref Vector3 ObjectPosition => ref _block->ObjectPosition;
    /// <summary>+0x10</summary>
    public ref EnbLightEnvironmentEntries Entries => ref _block->Entries;
    /// <summary>+0xB0</summary>
    public ref Vector3 Ambient => ref _block->Ambient;
    /// <summary>+0xBC</summary>
    public ref EnbLightEnvironmentViewEntries ViewEntries => ref _block->ViewEntries;
    /// <summary>+0x11C</summary>
    public ref EnbLightEnvironmentEntry FillLight => ref _block->FillLight;
    /// <summary>+0x144</summary>
    public ref float FillIntensity => ref _block->FillIntensity;

    /// <summary>AllocateMemory(0x148) and 009853B0: the count, the position, the ambient and the fill intensity 0; the rest is left as the
    /// memory is.</summary>
    public EnbLightEnvironmentClass()
    {
        _block = EnbRetailHeap.AllocateMemory<Block>();
        _block->Count = 0;
        _block->ObjectPosition = Vector3.Zero;
        _block->Ambient = Vector3.Zero;
        _block->FillIntensity = 0f;
        EnbMaterialBlocks.Made();
    }

    /// <summary>009853E0 (RET), then FreeMemory.</summary>
    public void Free()
    {
        if (_block == null) return;
        EnbRetailHeap.FreeMemory(_block);
        EnbMaterialBlocks.Freed();
    }

    /// <summary>Whether the pointer is null.</summary>
    public bool IsNull => _block == null;

    /// <summary>The same object (the pointers).</summary>
    public bool Equals(EnbLightEnvironmentClass other) => _block == other._block;
    public override bool Equals(object? obj) => obj is EnbLightEnvironmentClass other && Equals(other);
    public override int GetHashCode() => ((nint)_block).GetHashCode();
    public static bool operator ==(EnbLightEnvironmentClass a, EnbLightEnvironmentClass b) => a.Equals(b);
    public static bool operator !=(EnbLightEnvironmentClass a, EnbLightEnvironmentClass b) => !a.Equals(b);

    /// <summary>The whole-object copy (REP MOVSD of 0x52 dwords, 00A08750).</summary>
    public void CopyFrom(EnbLightEnvironmentClass source) => *_block = *source._block;

    /// <summary>Reset 009853F0(position, ambient): the count 0, the position +0x04..+0x0C, the ambient +0xB0..+0xB8.</summary>
    public void Reset(in Vector3 position, in Vector3 ambient)
    {
        Count = 0;
        ObjectPosition = position;
        Ambient = ambient;
    }

    /// <summary>Add_Light 00985430(light): by the type +0x8C: 0 point and 2 spot build the entry by 00984F60 (with the object position),
    /// 1 directional by 00985230; any other type builds none and the stack entry (local_28..local_4) is used as it is: nothing in the
    /// call wrote it, so 0. With the fill intensity not 0 (FCOMP, TEST AH,0x40: equal or unordered skips) the diffuse times the light's
    /// intensity +0x98; the entry's ambient added into +0xB0 (a + env); a folded entry ends there. Otherwise, with L = (z*z + y*y) + x*x
    /// of its diffuse (stored), the first slot i whose (x*x + z*z) + y*y is below L (FCOMPP, TEST AH,0x41: below, equal or unordered go
    /// on) takes it: the slots from the count down to i + 1 below 4 take the one before them, slot i the entry, the count + 1 capped at
    /// 4. Past the last slot it is appended while the count is below 4.</summary>
    public void AddLight(EnbLightClass light)
    {
        EnbLightEnvironmentEntry entry;
        switch (light.Type)
        {
            case 0:
            case 2:
                entry = BuildPointOrSpot(light, ObjectPosition);
                break;
            case 1:
                entry = BuildDirectional(light);
                break;
            default:
                entry = default; // local_28..local_4 unwritten: 0
                break;
        }
        if (!EqualOrUnordered(FillIntensity, 0f))
        {
            float intensity = light.Intensity;
            entry.Diffuse.X = entry.Diffuse.X * intensity;
            entry.Diffuse.Y = entry.Diffuse.Y * intensity;
            entry.Diffuse.Z = entry.Diffuse.Z * intensity;
        }
        Ambient.X = entry.Ambient.X + Ambient.X;
        Ambient.Y = entry.Ambient.Y + Ambient.Y;
        Ambient.Z = entry.Ambient.Z + Ambient.Z;
        if (entry.Folded) return;
        int count = Count;
        if (count > 0)
        {
            float l = (entry.Diffuse.Z * entry.Diffuse.Z + entry.Diffuse.Y * entry.Diffuse.Y) + entry.Diffuse.X * entry.Diffuse.X;
            for (int i = 0; i < count; i++)
            {
                var d = Entries[i].Diffuse;
                float e = (d.X * d.X + d.Z * d.Z) + d.Y * d.Y;
                if (!(l > e)) continue;
                for (int j = count; j > i; j--)
                    if (j < 4) Entries[j] = Entries[j - 1];
                Entries[i] = entry;
                int next = Count + 1;
                Count = next < 4 ? next : 4;
                return;
            }
        }
        if (count < 4)
        {
            Entries[count] = entry;
            Count = Count + 1;
        }
    }

    /// <summary>Pre_Render_Update 00985660(view): the fill light 00985840; then per entry the view entry's diffuse is the
    /// entry's, its direction d in view space x = (m21*d.y + d.x*m11) + m31*d.z, y = (d.z*m32 + d.x*m12) + d.y*m22,
    /// z = (d.z*m33 + d.x*m13) + m23*d.y (each stored), and (z*z + x*x) + y*y equal to 0 (or unordered) sets x = 1.</summary>
    public void PreRenderUpdate(in EnbMatrix3D view)
    {
        ComputeFillLight();
        for (int i = 0; i < Count; i++)
        {
            ref var target = ref ViewEntries[i];
            ref var source = ref Entries[i];
            target.Diffuse = source.Diffuse;
            var d = source.Direction;
            float x = (view.M21 * d.Y + d.X * view.M11) + view.M31 * d.Z;
            target.Direction.X = x;
            float y = (d.Z * view.M32 + d.X * view.M12) + d.Y * view.M22;
            target.Direction.Y = y;
            float z = (d.Z * view.M33 + d.X * view.M13) + view.M23 * d.Y;
            target.Direction.Z = z;
            if (EqualOrUnordered((z * z + x * x) + y * y, 0f)) target.Direction.X = 1f;
        }
    }

    /// <summary>00984F60(entry, light, position) for point and spot lights: the light's translation (00941E60:
    /// Validate_Transform, then +0x28 / +0x38 / +0x48) minus the position is the direction (stored), len =
    /// sqrt((z*z + y*y) + x*x) (each stored); len above 0 (FCOM, TEST AH,0x41) scales it by 1 / len. The attenuation
    /// a = 1.0 - (len - start +0xC8) / (end +0xCC - start); below 0 (or unordered) 0, above 1 1. For a spot (type 2):
    /// the local direction +0xDC..+0xE4 read, Validate_Transform (vt+0x4C), w = its world direction (x = (z*m13 +
    /// y*m12) + x*m11, y = (z*m23 + y*m22) + x*m21, z = (y*m32 + z*m33) + x*m31), a = ((((-w.y*d.y) + (-w.z*d.z)) +
    /// (-w.x*d.x)) - cos +0xD4) / (1 - cos) * a, clamped the same way. The ambient +0x9C and diffuse +0xA8 copied; with
    /// the squared diffuse (x*x + y*y) + z*z not above 00C0B744 (FILD; FCOMPP, TEST AH,1: ordered only) the entry is folded (+0x24 =
    /// 1): ambient = a*ambient, then each ambient channel + (a*00B12F50)*diffuse, the diffuse 0; else (+0x24 = 0) the
    /// ambient and diffuse each times a.</summary>
    private static EnbLightEnvironmentEntry BuildPointOrSpot(EnbLightClass light, Vector3 position)
    {
        light.ValidateTransform();
        var t = new Vector3(light.Transform.M14, light.Transform.M24, light.Transform.M34);
        EnbLightEnvironmentEntry entry = default;
        float dx = t.X - position.X;
        float dy = t.Y - position.Y;
        float dz = t.Z - position.Z;
        entry.Direction = new Vector3(dx, dy, dz);
        float sum = (dz * dz + dy * dy) + dx * dx;
        float len = MathF.Sqrt(sum);
        if (len > 0f)
        {
            float inv = 1f / len;
            entry.Direction.X = inv * entry.Direction.X;
            entry.Direction.Y = inv * entry.Direction.Y;
            entry.Direction.Z = inv * entry.Direction.Z;
        }
        float start = light.AttenuationStart;
        float a = 1f - (len - start) / (light.AttenuationEnd - start);
        a = Clamp01(a);
        if (light.Type == 2)
        {
            float lx = light.Direction.X, ly = light.Direction.Y, lz = light.Direction.Z;
            light.ValidateTransform();
            ref readonly var m = ref light.Transform;
            float wx = (lz * m.M13 + ly * m.M12) + lx * m.M11;
            float wy = (lz * m.M23 + ly * m.M22) + lx * m.M21;
            float wz = (ly * m.M32 + lz * m.M33) + lx * m.M31;
            float cos = light.SpotCosine;
            float nwx = -wx, nwy = -wy, nwz = -wz;
            float dot = ((nwy * entry.Direction.Y) + (nwz * entry.Direction.Z)) + (nwx * entry.Direction.X);
            a = Clamp01((dot - cos) / (1f - cos) * a);
        }
        entry.Ambient = light.Ambient;
        entry.Diffuse = light.Diffuse;
        var df = entry.Diffuse;
        float d2 = (df.X * df.X + df.Y * df.Y) + df.Z * df.Z;
        if (FoldLimit >= d2)
        {
            entry.Folded = true;
            entry.Ambient.X = a * entry.Ambient.X;
            entry.Ambient.Y = a * entry.Ambient.Y;
            entry.Ambient.Z = a * entry.Ambient.Z;
            float share = a * FoldShare;
            float sx = share * df.X;
            float sy = share * df.Y;
            float sz = share * df.Z;
            entry.Ambient.X = sx + entry.Ambient.X;
            entry.Ambient.Y = sy + entry.Ambient.Y;
            entry.Ambient.Z = sz + entry.Ambient.Z;
            entry.Diffuse = default;
            return entry;
        }
        entry.Folded = false;
        entry.Ambient.X = a * entry.Ambient.X;
        entry.Ambient.Y = a * entry.Ambient.Y;
        entry.Ambient.Z = a * entry.Ambient.Z;
        entry.Diffuse.X = a * entry.Diffuse.X;
        entry.Diffuse.Y = a * entry.Diffuse.Y;
        entry.Diffuse.Z = a * entry.Diffuse.Z;
        return entry;
    }

    /// <summary>00985230(entry, light) for a directional light: Validate_Transform (vt+0x4C), the direction minus the
    /// transform's third column (-m13, -m23, -m33), +0x24 = 0, the ambient +0x9C and diffuse +0xA8 copied.</summary>
    private static EnbLightEnvironmentEntry BuildDirectional(EnbLightClass light)
    {
        light.ValidateTransform();
        EnbLightEnvironmentEntry entry = default;
        entry.Folded = false;
        entry.Direction = new Vector3(-light.Transform.M13, -light.Transform.M23, -light.Transform.M33);
        entry.Ambient = light.Ambient;
        entry.Diffuse = light.Diffuse;
        return entry;
    }

    /// <summary>00985840, the fill light (asm 00985840..00985DCB): nothing with no entries or the fill intensity 0 (or
    /// unordered). Else from the first up to 3 entries: L0 = (x*x + y*y) + z*z of entry 0's diffuse, D and C start as
    /// entry 0's direction and diffuse; each further entry adds w = ((x*x + z*z) + y*y of its diffuse) / L0 times its
    /// direction and diffuse (an ambient sum on the x87 stack is popped unused). D (unless (z*z + y*y) + x*x is 0 or
    /// unordered) times 00447C40((y*y + z*z) + x*x). max / min of C by the asm's FCOMs; max 0 (or unordered): hue -1,
    /// saturation 0; else s = (max - min) / max, s 0 (or unordered): hue -1; else the channel equal to max (x, then
    /// y, then z; equal or unordered) gives (y - z) / d, (z - x) / d + 2, (x - y) / d + 4, times 60, below 0 (or
    /// unordered) + 360 (no channel matches: local_4c, written only by the three cases, is 0 in this call). Hue + 180, above 360 - 360. v = max *
    /// +0x144. s 0: the fill diffuse (v, v, v); else hue 360 counts as 0, h = hue * 0.016666668, i = __ftol(floor(h)),
    /// f = h - i, p = (1 - s)v, q = (1 - s*f)v, t = (1 - (1 - f)s)v, by i: 0 (v, t, p), 1 (q, v, p), 2 (p, v, t),
    /// 3 (p, q, v), 4 (t, p, v), 5 (v, p, q), any other i leaves it. The fill direction D * -1, its ambient 0, +0x140 =
    /// 0; it goes to slot 3 with 4 entries, else to slot count (count + 1); the summed ambient + its ambient.</summary>
    private void ComputeFillLight()
    {
        int count = Count;
        if (count == 0 || EqualOrUnordered(FillIntensity, 0f)) return;
        var d0 = Entries[0].Diffuse;
        float l0 = (d0.X * d0.X + d0.Y * d0.Y) + d0.Z * d0.Z;
        var d = Entries[0].Direction;
        var c = Entries[0].Diffuse;
        int n = count < 3 ? count : 3;
        for (int k = 1; k < n; k++)
        {
            ref var e = ref Entries[k];
            var ed = e.Diffuse;
            float w = ((ed.X * ed.X + ed.Z * ed.Z) + ed.Y * ed.Y) / l0;
            float wdx = w * e.Direction.X;
            float wdy = w * e.Direction.Y;
            float wdz = w * e.Direction.Z;
            d.X = wdx + d.X;
            d.Y = d.Y + wdy;
            d.Z = d.Z + wdz;
            float wcx = w * ed.X;
            float wcy = w * ed.Y;
            float wcz = w * ed.Z;
            c.X = wcx + c.X;
            c.Y = c.Y + wcy;
            c.Z = c.Z + wcz;
        }
        float dxx = d.X * d.X;
        if (!EqualOrUnordered((d.Z * d.Z + d.Y * d.Y) + dxx, 0f))
        {
            float r = EnbCollisionMath.InvSqrt((d.Y * d.Y + d.Z * d.Z) + dxx);
            d.X = r * d.X;
            d.Y = d.Y * r;
            d.Z = d.Z * r;
        }
        float max = c.X > c.Y ? c.X : c.Y;
        if (!(max > c.Z)) max = c.Z;
        float min = BelowOrUnordered(c.X, c.Y) ? c.X : c.Y;
        if (!BelowOrUnordered(min, c.Z)) min = c.Z;
        float hue, sat;
        if (EqualOrUnordered(max, 0f))
        {
            hue = -1f;
            sat = 0f;
        }
        else
        {
            float delta = max - min;
            sat = delta / max;
            if (EqualOrUnordered(sat, 0f)) hue = -1f;
            else
            {
                float h;
                if (EqualOrUnordered(c.X, max)) h = (c.Y - c.Z) / delta;
                else if (EqualOrUnordered(c.Y, max)) h = (c.Z - c.X) / delta + 2f;
                else if (EqualOrUnordered(c.Z, max)) h = (c.X - c.Y) / delta + 4f;
                else h = 0f; // local_4c: no case wrote it in this call
                hue = h * 60f;
                if (BelowOrUnordered(hue, 0f)) hue = hue + 360f;
            }
        }
        hue = hue + HueOffset;
        if (hue > 360f) hue = hue - 360f;
        float v = max * FillIntensity;
        if (EqualOrUnordered(sat, 0f))
        {
            FillLight.Diffuse = new Vector3(v, v, v);
        }
        else
        {
            float sector = (EqualOrUnordered(hue, 360f) ? 0f : hue) * Sixtieth;
            int i = (int)EnbX87.Ftol(EnbX87.CrtFloor(sector));
            float f = sector - i;
            float p = (1f - sat) * v;
            float q = (1f - sat * f) * v;
            float t = (1f - (1f - f) * sat) * v;
            if ((uint)i <= 5)
            {
                FillLight.Diffuse = i switch
                {
                    0 => new Vector3(v, t, p),
                    1 => new Vector3(q, v, p),
                    2 => new Vector3(p, v, t),
                    3 => new Vector3(p, q, v),
                    4 => new Vector3(t, p, v),
                    _ => new Vector3(v, p, q),
                };
            }
        }
        FillLight.Ambient = default;
        FillLight.Direction = new Vector3(d.X * -1f, d.Y * -1f, d.Z * -1f);
        FillLight.Folded = false;
        int slot = Count;
        if (slot == 4) slot = 3;
        else Count = slot + 1;
        Ambient.X = Ambient.X + FillLight.Ambient.X;
        Ambient.Y = FillLight.Ambient.Y + Ambient.Y;
        Ambient.Z = FillLight.Ambient.Z + Ambient.Z;
        // +0x134..+0x13C: what an earlier call wrote, or what the memory held before any (a sector outside 0..5 leaves it).
        Entries[slot] = FillLight;
    }

    /// <summary>The clamp of 00984F60: below 0 (or unordered; FCOM, TEST AH,1) 0, above 1 (TEST AH,0x41) 1.</summary>
    private static float Clamp01(float a) => BelowOrUnordered(a, 0f) ? 0f : a > 1f ? 1f : a;

    private static bool EqualOrUnordered(float a, float b) => !(a < b) && !(a > b);

    private static bool BelowOrUnordered(float a, float b) => !(a >= b);
}
