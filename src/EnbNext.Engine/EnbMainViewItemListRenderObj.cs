using System.Numerics;
using EnbNext.Assets;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>One 0x20-byte star item of the 00AEA258 object's vector +0x90: +0 the PointGroupClass (deleted through
/// vt+0(1)), +4..+0x14 five share buffers (count at +4), +0x18 the star count, which is also its cost against the walk
/// budget, +0x1C the Quads byte, which doubles the cost. 004829E0 zeroes it (+0..+0x18 = 0, +0x1C = 0) before 00481DB0.</summary>
public sealed class EnbMainViewRenderItem
{
    /// <summary>+0: the point group, deleted by 00481A50 through vt+0(1).</summary>
    public EnbPointGroupClass? Owned;
    /// <summary>+4, +8, +0xC, +0x10, +0x14: counted, released by 00481A50 (the order +0x14, +0x10, +0xC, +8, +4).</summary>
    private void ReleaseBuffers()
    {
        EnbShareBuffer.Release(ref Frames);
        EnbShareBuffer.Release(ref Shades);
        EnbShareBuffer.Release(ref Sizes);
        EnbShareBuffer.Release(ref Buffer08);
        EnbShareBuffer.Release(ref Positions);
    }

    /// <summary>+0x18: NumStars.</summary>
    public int Cost;
    /// <summary>+0x1C: Quads (the cost counts twice).</summary>
    public bool DoubleCost;

    /// <summary>+4: the star directions (Vector3 buffer 00AEA230).</summary>
    public EnbShareBuffer<Vector3> Positions;
    /// <summary>+8: a second Vector3 buffer, allocated and never written by 00481DB0.</summary>
    public EnbShareBuffer<Vector3> Buffer08;
    /// <summary>+0xC: the star sizes (float buffer 00AEA224).</summary>
    public EnbShareBuffer<float> Sizes;
    /// <summary>+0x10: the per-star byte q3 * 255 (byte buffer 00AEA218).</summary>
    public EnbShareBuffer<byte> Shades;
    /// <summary>+0x14: the per-star frame index (byte buffer 00AEA218).</summary>
    public EnbShareBuffer<byte> Frames;

    /// <summary>BE3468..BE3494: the static identity 3x4 00481B70 builds on its first call (guard bit 0 of BE3460).</summary>
    public static readonly EnbMatrix3D StaticIdentity = new() { M11 = 1f, M22 = 1f, M33 = 1f };

    /// <summary>00481B70(rinfo, budget) (thiscall, RET 8): n = budget as unsigned, halved (SHR) with Quads; FILD qword n
    /// against FILD +0x18 stored as a float: count = __ftol of that float when it is below n (FCOMP, TEST AH,1), else of
    /// n. The camera's view matrix (00945BF0: CameraUpdateProjection, then +0x354) copied with its translation (m3, m7,
    /// m11) set to 0; 008D3260(+8's array, +4's array, that matrix, count); Set_Arrays 00954600(+8, 0, 0, +0xC, +0x10,
    /// +0x14, count, 0, 0, 0, 0); then Render 00954960(rinfo, BE3468).</summary>
    public void Render(ref EnbRenderInfoClass rinfo, int budget)
    {
        uint n = unchecked((uint)budget);
        if (DoubleCost) n >>= 1;
        float stars = Cost;
        // both exact in the 64-bit mantissa, compared without a rounding
        int count = (double)stars < (double)n ? (int)EnbX87.Ftol(stars) : unchecked((int)EnbX87.Ftol(n));
        var camera = rinfo.Camera;
        camera.UpdateProjection();
        var view = camera.View;
        view.M14 = 0f;
        view.M24 = 0f;
        view.M34 = 0f;
        EnbMeshDeform.Transform3x4(Buffer08, Positions, view, count);
        Owned!.SetArrays(Buffer08, default, default, Sizes, Shades, Frames, count, 0, 0, 0, 0);
        Owned.Render(ref rinfo, StaticIdentity);
    }

    /// <summary>00481A50: +0 deleted (vt+0(1), 00954520) and cleared, then +0x14, +0x10, +0xC, +8, +4 each released and
    /// cleared.</summary>
    public void Destroy()
    {
        Owned?.ScalarDeletingDestructor(1);
        Owned = null;
        ReleaseBuffers();
    }

    /// <summary>00481DB0(ini, section) (thiscall, RET 8). A null or empty section asserts (lines 0x60 / 0x61) and gives
    /// false; a section the ini does not have (009C8DD0) gives false with nothing made. Otherwise: the Halton generator
    /// 009D3CF0(5, 0); +0 = a new PointGroupClass 009544C0 with shader DAT_00C010F8 | 7 (00954880), point size 1.0 (00954770)
    /// and colour (1, 1, 1) (00954730); Texture (00B71C70, 009CB020, default "") through Get_Texture (DAT_00BFAEE0
    /// vt+0x30(name, 0, 0, 1)) given to 00954830 (which adds its reference; the local holding Get_Texture's is released at
    /// the end); TextureLog2Width (0) to 009548B0; Quads (false) into +0x1C and 009547D0(Quads != 0); NumStars (1000) into
    /// +0x18; MinSize (0.0), MaxSize (1.0), QMCOffset (0), PickRandomly (true), Hemisphere (false). range = MaxSize -
    /// MinSize; frames = (1 &lt;&lt; log2) squared from the unclamped integer. The five buffers of +0x18 entries (Vector3,
    /// Vector3, float, byte, byte) into +4..+0x14, each through a temporary that is released after the add (net count 1). The
    /// generator's index = QMCOffset; per star i: q0..q4 = 009D3D40; with Hemisphere r = _CIpow(1 - q1 * q1, 0.5) (00AE8728),
    /// z = q1, x = cos(a) * r, y = sin(a) * r; without it r = _CIpow((1 - q1) * q1, 0.5), z = 1 - (q1 + q1), x = (cos(a) * r)
    /// * 2, y = (sin(a) * r) * 2; a = q0 * 6.2831855 (00AE9B28); each component then * 100.0 (00AEA214); size = q2 * range +
    /// MinSize; shade = __ftol(q3 * 255.0) (00AE8BB8); frame = PickRandomly ? __ftol((float)frames * q4): i % frames. True at
    /// the end.</summary>
    public bool Load(EnbRetailIniDocument ini, string? section)
    {
        if (string.IsNullOrEmpty(section) || !ini.TryGetSection(section, out _)) return false;
        var assets = EnbW3DAssetManager.Instance!;
        var halton = new EnbHaltonSequence(5);
        var group = new EnbPointGroupClass();
        Owned?.ScalarDeletingDestructor(1);     // not in retail, which reads an item once and leaves the old group behind
        Owned = group;
        group.SetShader(EnbPointGroupClass.PresetShaderC010F8 | 7);
        group.SetPointSize(1f);
        group.SetPointColor(1f, 1f, 1f);
        string textureName = TextureValue(ini, section, "Texture");
        var texture = assets.GetTexture(textureName, 0, 0, true);
        group.SetTexture(texture);
        int log2 = EnbRetailIni.GetInt(ini, section, "TextureLog2Width", 0);
        group.SetFrameLog2Width((byte)log2);
        bool quads = EnbRetailIni.GetBool(ini, section, "Quads", false);
        DoubleCost = quads;
        group.SetPointMode(quads ? 1 : 0);
        Cost = EnbRetailIni.GetInt(ini, section, "NumStars", 1000);
        float minSize = EnbRetailIni.GetFloat(ini, section, "MinSize", 0f);
        float maxSize = EnbRetailIni.GetFloat(ini, section, "MaxSize", 1f);
        int qmcOffset = EnbRetailIni.GetInt(ini, section, "QMCOffset", 0);
        bool pickRandomly = EnbRetailIni.GetBool(ini, section, "PickRandomly", true);
        bool hemisphere = EnbRetailIni.GetBool(ini, section, "Hemisphere", false);
        int width = 1 << (log2 & 0x1F);
        float range = maxSize - minSize;
        int frames = unchecked(width * width);
        ReleaseBuffers();
        int stars = Math.Max(Cost, 0);
        Positions = EnbShareBuffer<Vector3>.MakeZeroed(stars);
        Buffer08 = EnbShareBuffer<Vector3>.MakeZeroed(stars);
        Sizes = EnbShareBuffer<float>.MakeZeroed(stars);
        Shades = EnbShareBuffer<byte>.MakeZeroed(stars);
        Frames = EnbShareBuffer<byte>.MakeZeroed(stars);
        var positions = Positions;
        var sizes = Sizes;
        var shades = Shades;
        var frameIndices = Frames;
        halton.Index = qmcOffset;
        Span<float> q = stackalloc float[5];
        for (int i = 0; i < Cost; i++)
        {
            halton.Next(q);
            float x, y, z;
            if (hemisphere)
            {
                float t = q[1] * q[1];
                float r = EnbX87.CrtPow(1f - t, 0.5f);
                float a = q[0] * 6.2831855f;
                // FSIN / FCOS of the stored angle, each multiplied by r at 24 bits.
                y = (float)(Math.Sin(a) * r);
                x = (float)(Math.Cos(a) * r);
                z = q[1];
            }
            else
            {
                float r = EnbX87.CrtPow((1f - q[1]) * q[1], 0.5f);
                z = 1f - (q[1] + q[1]);
                float a = q[0] * 6.2831855f;
                y = (float)(Math.Sin(a) * r);
                y = y + y;
                x = (float)(Math.Cos(a) * r);
                x = x + x;
            }
            positions[i] = new Vector3(x * 100f, y * 100f, z * 100f);
            sizes[i] = q[2] * range + minSize;
            shades[i] = unchecked((byte)EnbX87.Ftol(q[3] * 255f));
            frameIndices[i] = pickRandomly
                ? unchecked((byte)EnbX87.Ftol((float)frames * q[4]))
                : unchecked((byte)(i % frames));
        }
        texture?.ReleaseRef();
        return true;
    }

    /// <summary>009CB020(ini, out, section, key, default ""): the value as written (not trimmed or cut), or the default
    /// when the section or key is missing.</summary>
    private static string TextureValue(EnbRetailIniDocument ini, string section, string key)
        => ini.TryGetSection(section, out var values) && values.TryGetValue(key, out string? raw) ? raw : "";
}

/// <summary>The 0xA4 render object MainView keeps at +0x134 (vtable 00AEA258, +8 00AEA240, +0x10 00AEA23C; constructor
/// 004826E0 over RenderTransformBaseCtor): +0x8C a byte and +0xA0 a budget, both the constructor's argument (client
/// +0x115C); +0x90 / +0x94 / +0x98 a vector of items, +0x9C 0; Bits |= 0x800. It holds the star field (stars.ini).</summary>
public sealed class EnbMainViewItemListRenderObj : EnbRenderObjClass
{
    /// <summary>+0x8C: the argument's low byte.</summary>
    public byte Byte8C;
    /// <summary>+0x90..+0x98: the items.</summary>
    public readonly List<EnbMainViewRenderItem?> Items = [];
    /// <summary>+0x9C: the summed cost of the items (004829E0), 0 after the constructor and the destructor.</summary>
    public int Field9C;
    /// <summary>+0xA0: the walk budget.</summary>
    public int Budget;

    /// <summary>004826E0(value): the base, +0x8C = (byte)value, +0x90..+0x9C = 0, +0xA0 = value, the vtables, Bits |= 0x800.</summary>
    public EnbMainViewItemListRenderObj(int value)
    {
        Byte8C = (byte)value;
        Budget = value;
        Bits |= EnbRenderObjBits.ForceVisible;
    }

    /// <summary>vt+8 = 00483740: 0.</summary>
    public override EnbRenderObjClass Clone() => null!;

    /// <summary>vt+0xC = 004628B0 (the base's): -1.</summary>
    public override int GetClassId() => -1;

    /// <summary>vt+0x20 = 00482E00: +0x9C.</summary>
    public override int GetNumPolys() => Field9C;

    /// <summary>vt+0x114 = 00482E20: +0x9C (FILD), or the budget +0xA0 as an unsigned number (FILD of a zero-extended qword,
    /// stored as a float) when that is below it.</summary>
    public override float GetCost()
    {
        float cost = Field9C, budget = (uint)Budget;
        return budget < cost ? budget : cost;
    }

    /// <summary>vt+0x24 = 00482D80(rinfo): budget = +0xA0; with items, each in order rendered (00481B70(rinfo, budget),
    /// the budget left before it) and budget -= its +0x18 (doubled when its +0x1C is set); the walk stops once the
    /// budget is 0 or below (the first item is always rendered).</summary>
    public override void Render(ref EnbRenderInfoClass rinfo)
    {
        int budget = Budget;
        for (int i = 0; i < Items.Count; i++)
        {
            var item = Items[i]!;
            item.Render(ref rinfo, budget);
            int cost = item.Cost;
            if (item.DoubleCost) cost <<= 1;
            budget -= cost;
            if (budget <= 0) break;
        }
    }

    /// <summary>004829E0(sector) (thiscall, RET 4): +0x9C = 0; every non-null item destroyed (00481A50) and freed;
    /// the vector emptied (00482EB0); then "stars.ini" (00B71CE0, IniDocumentLoadFile 009C82E0) read: when loaded,
    /// <see cref="FillStars"/>.</summary>
    public void LoadStars(IEnbFileFactory files, int sector)
    {
        Field9C = 0;
        foreach (var item in Items) item?.Destroy();
        Items.Clear();
        if (EnbRenderStateListStore.ReadIni(files, "stars.ini") is { } ini) FillStars(ini, sector);
    }

    /// <summary>The loaded part of 004829E0: items from "STAR%.4d\%d" (00B71CD0) of (sector, i) for i = 0, 1, ... while
    /// 00481DB0 succeeds, each pushed (00483250(end, 1, &amp;item)); the failing item destroyed (00481A50) and freed. None:
    /// the same with the sector rounded down to a multiple of 100 (IMUL 0x51EB851F, SAR 5: signed / 100, then * 100);
    /// none again: "Default\%d" (00B71CC0) of i, pushed with 00483020. Then +0x9C = the sum of every item's +0x18,
    /// doubled for those with +0x1C.</summary>
    public void FillStars(EnbRetailIniDocument ini, int sector)
    {
        int count = LoadRun(ini, i => $"STAR{Pad4(sector)}\\{i}");
        if (count == 0)
        {
            int rounded = sector / 100 * 100;
            count = LoadRun(ini, i => $"STAR{Pad4(rounded)}\\{i}");
            if (count == 0) LoadRun(ini, i => $"Default\\{i}");
        }
        Field9C = 0;
        foreach (var item in Items)
        {
            int cost = item!.Cost;
            if (item.DoubleCost) cost <<= 1;
            Field9C += cost;
        }
    }

    private int LoadRun(EnbRetailIniDocument ini, Func<int, string> name)
    {
        int i = 0;
        while (true)
        {
            var item = new EnbMainViewRenderItem();
            if (!item.Load(ini, name(i)))
            {
                item.Destroy();
                return i;
            }
            Items.Add(item);
            i++;
        }
    }

    /// <summary>printf "%.4d": at least four digits, the sign before them.</summary>
    private static string Pad4(int value) => value < 0 ? "-" + (-(long)value).ToString("D4") : value.ToString("D4");

    /// <summary>The destructor 00482790 (vt+4 = 00482760): +0x9C = 0; every non-null item destroyed (00481A50) and freed;
    /// the vector emptied and freed; then the base destructor.</summary>
    protected override void Destruct()
    {
        Field9C = 0;
        foreach (var item in Items) item?.Destroy();
        Items.Clear();
        base.Destruct();
    }
}

/// <summary>The options manager (g_OptionsManager) as 00514480 reads it: OptionsManagerGetBoolean 00414FB0 and
/// OptionsManagerGetFloat 00415E6F by name.</summary>
public interface IEnbMainViewOptions
{
    bool GetBoolean(string name);
    float GetFloat(string name);
}
