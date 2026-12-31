using System.Numerics;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The game's helpers on the walled UI element: the block colour fill 006B7230, the next vertex's UV 006B71E0, the
/// description's UV array 0051A4F0 and the model's shader 0051A650.</summary>
public static class EnbInterfaceElementGameHelpers
{
    /// <summary>006B7230(block) (thunk 0040C55E): the description's colour array of the block (0048FE60, made when
    /// missing); the block's colour (+0xB8 + 0x10 * block) copied, clamped as 00490070 inlines it (the CMOV bit 00C1EC94
    /// picks the integer form) and packed under FLDCW 0xC00 (the sequence of 0067EA70, <see
    /// cref="EnbInterfaceElementRenderObj.PackColour"/>); the packed word stored at every vertex below +0xE0; then the
    /// block's byte (+0xD8 + block) = 1.</summary>
    public static void FillBlockColour(EnbInterfaceElementRenderObj element, int block)
    {
        var words = element.Model!.Material!.GetColourArray(block, true)!;
        Span<float> c = stackalloc float[4];
        c[0] = element.Colours[block].X;
        c[1] = element.Colours[block].Y;
        c[2] = element.Colours[block].Z;
        c[3] = element.Colours[block].W;
        EnbPointGroupClass.ClampColour(c);
        uint packed = EnbInterfaceElementRenderObj.PackColour(c);
        for (int i = 0; i < element.FieldE0; i++) words[i] = packed;
        element.ColourFlags[block] = 1;
    }

    /// <summary>006B71E0(u, v, set) (thunk 00406ACD): the description's UV array of the set (0051A4F0, made when missing)
    /// gets (u, v) at the next vertex (+0xE0).</summary>
    public static void SetNextVertexUV(EnbInterfaceElementRenderObj element, float u, float v, int set)
    {
        var uv = GetUVArray(element.Model!.Material!, set, true)!;
        uv[element.FieldE0].X = u;
        uv[element.FieldE0].Y = v;
    }

    /// <summary>0051A4F0(set, create) (thunk 0040B5E6; this = the description): with create and no array at +0xC + 4 *
    /// set, a new 0x14-byte one (count 1, vtable 00AED570) of VertexCount (+4) two-float entries (left as
    /// the allocation holds them) with its +0x10 word -1; returns its data, null without one.</summary>
    public static EnbShareBuffer<Vector2> GetUVArray(EnbMaterialDescription description, int set, bool create)
    {
        if (create && description.UVArrays[set].IsNull)
        {
            description.UVArrays[set] = EnbShareBuffer<Vector2>.MakeHashed(description.VertexCount);
        }
        return description.UVArrays[set];
    }

    /// <summary>0051A650(shader, pass) (thunk 00410AA0; this = the 2D model): the shader (a dword, copied by 00497330)
    /// set as the description's (+0x7C) whole-pass shader 00946D00.</summary>
    public static void SetModelShader(EnbRender2DClass model, uint shader, int pass)
        => model.Material!.SetShader(shader, pass);

    /// <summary>The new white vertex material 006E2290 / 006E1AB0 build (0x70, 0092E8D0): diffuse 0 (0092EE80), specular
    /// 0 (0092EF10), ambient 0 (0092EDF0), emissive 1 (0092EFA0); given to the element's pass 0 in place (00976A60(vmat,
    /// 1, 0)), then the creator's reference released.</summary>
    internal static void SetWhiteVertexMaterial(EnbInterfaceElementRenderObj element)
    {
        var vmat = new EnbVertexMaterialClass();
        vmat.SetDiffuse(new Vector3(0f, 0f, 0f));
        vmat.SetSpecular(new Vector3(0f, 0f, 0f));
        vmat.SetAmbient(new Vector3(0f, 0f, 0f));
        vmat.SetEmissive(new Vector3(1f, 1f, 1f));
        element.SetVertexMaterialSlot(vmat, true, 0);
        vmat.ReleaseRef();
    }

    /// <summary>The x87 clamp 006E1AB0 / 006E20A0 / 006E1F60 inline: FCOM 0.0 (00AE7244) with C0 set (below or unordered)
    /// gives 0.0; else FCOM 1.0 (00AE7240) with neither C0 nor C3 (above) gives 1.0; else the value.</summary>
    internal static float Clamp01(float v)
    {
        if (!(v >= 0f)) return 0f;
        if (v > 1f) return 1f;
        return v;
    }

    /// <summary>One x87 FLD / FSTP pair: a signalling NaN comes out quiet.</summary>
    internal static float Fld(float v) => BitConverter.Int32BitsToSingle(EnbX87.FldFstp(BitConverter.SingleToInt32Bits(v)));
}

/// <summary>The rect3d.cpp quad (constructor 006E2290; 0xF4; vtables 00AFFB08 / 00AFFAF0 at +8 / 00AFFAEC at +0x10) on
/// the walled UI element 00976320. Slots that differ from the element's 00B12A44: vt+4 006E2680 (006E28F0: the vtables,
/// then the element's 009767F0), Clone 006E2920, Class_ID 00685840 (0x1000A), vt+0x58 006E29C0 and vt+0x5C 006E29F0;
/// the rest are the element's.</summary>
public class EnbRect3DRenderObj : EnbInterfaceElementRenderObj
{
    /// <summary>006E2290(colour, rect): the element 00976320(2, 4); the vtables; Bits |= 0x800; the white vertex material
    /// on pass 0; the shader 00C0118C &amp; 0xFFF7FFF7 | 7 on pass 0 (0051A650); the model's Bits |= 0x10; +0xE4 and +0xEC
    /// 0; with the +0xD8 byte clear the block 0 colour fill (006B7230(0)); the colour's four dwords to +0xB8..+0xC4; then
    /// four vertices, each vt+0x1D4(x, y, 0), the UV set 0 entry (0, 0) (0051A4F0) and the append 00976010: (r0, r1), (r2
    /// + r0, r1), (r0, r1 - r3), (r2 + r0, r1 - r3), every coordinate through an x87 FLD / FSTP or an FADD / FSUB (FLD r2,
    /// FADD r0; FLD r1, FSUB r3); +0xE4 0; the identity 3x4 (all twelve words written) through TransformSetMatrix3x4
    /// 00941C20 called directly; the model's Bits |= 1, |= 2, |= 4.</summary>
    public EnbRect3DRenderObj(in Vector4 colour, in Vector4 rect) : base(2, 4)
    {
        Bits |= EnbRenderObjBits.ForceVisible;
        EnbInterfaceElementGameHelpers.SetWhiteVertexMaterial(this);
        EnbInterfaceElementGameHelpers.SetModelShader(Model!, (EnbBoxRenderObjClass.PresetShaderC0118C & 0xFFF7FFF7u) | 7u, 0);
        Model!.Bits |= (EnbMeshModelBits)0x10;
        FieldE4 = 0;
        FieldEC = 0;
        if (ColourFlags[0] == 0) EnbInterfaceElementGameHelpers.FillBlockColour(this, 0);
        Colours[0].X = colour.X;
        Colours[0].Y = colour.Y;
        Colours[0].Z = colour.Z;
        Colours[0].W = colour.W;
        SetNextVertexPosition(EnbInterfaceElementGameHelpers.Fld(rect.X), EnbInterfaceElementGameHelpers.Fld(rect.Y), 0f);
        AppendCornerWithZeroUV();
        SetNextVertexPosition(rect.Z + rect.X, EnbInterfaceElementGameHelpers.Fld(rect.Y), 0f);
        AppendCornerWithZeroUV();
        SetNextVertexPosition(EnbInterfaceElementGameHelpers.Fld(rect.X), rect.Y - rect.W, 0f);
        AppendCornerWithZeroUV();
        SetNextVertexPosition(rect.Z + rect.X, rect.Y - rect.W, 0f);
        AppendCornerWithZeroUV();
        FieldE4 = 0;
        var identity = new EnbMatrix3D
        {
            M11 = 1f, M12 = 0f, M13 = 0f, M14 = 0f,
            M21 = 0f, M22 = 1f, M23 = 0f, M24 = 0f,
            M31 = 0f, M32 = 0f, M33 = 1f, M34 = 0f,
        };
        base.SetTransform(in identity);
        Model!.Bits |= (EnbMeshModelBits)1;
        Model!.Bits |= (EnbMeshModelBits)2;
        Model!.Bits |= (EnbMeshModelBits)4;
    }

    /// <summary>006E2920's object: the element copy 00976590, the vtables.</summary>
    protected EnbRect3DRenderObj(EnbRect3DRenderObj source) : base(source)
    {
    }

    /// <summary>The UV set 0 entry of the next vertex (0, 0) through 0051A4F0 inline, then the append 00976010.</summary>
    private void AppendCornerWithZeroUV()
    {
        var uv = EnbInterfaceElementGameHelpers.GetUVArray(Model!.Material!, 0, true)!;
        uv[FieldE0].X = 0f;
        uv[FieldE0].Y = 0f;
        AppendVertex();
    }

    /// <summary>Clone 006E2920: a new 0xF4-byte object by the element copy 00976590 with this class's vtables (a
    /// subclass's clone is this class too), then ReportAssertionFailure("0" 00B6E944, rect3d.cpp 00B92CE8, 0x5C), and
    /// it is returned.</summary>
    public override EnbRenderObjClass Clone()
    {
        var copy = new EnbRect3DRenderObj(this);
        EnbRetailReport.ReportAssertionFailure(0x00B6E944, 0x00B92CE8, 0x5C);
        return copy;
    }

    /// <summary>006E2A90(rect) (thunk 004176E8, RET 4): the four corners again (vt+0x1D8): x, y, width and height, y the top one.</summary>
    public void SetRect(in Vector4 rect)
    {
        SetVertexPosition(0, rect.X, rect.Y, 0f);
        SetVertexPosition(1, rect.Z + rect.X, rect.Y, 0f);
        SetVertexPosition(2, rect.X, rect.Y - rect.W, 0f);
        SetVertexPosition(3, rect.Z + rect.X, rect.Y - rect.W, 0f);
    }

    /// <summary>Class_ID 00685840: 0x1000A.</summary>
    public override int GetClassId() => 0x1000A;

    /// <summary>vt+0x58 = 006E29C0(scene): the base 00942190, then scene vt+0x3C Register(this, 0).</summary>
    public override void SetSceneField(IEnbSceneClass? scene)
    {
        SetSceneFieldBase(scene);
        scene!.Register(this, 0);
    }

    /// <summary>vt+0x5C = 006E29F0(scene): scene vt+0x40 Unregister(this, 0), then the base 009421A0.</summary>
    public override void ClearSceneField(IEnbSceneClass? scene)
    {
        scene!.Unregister(this, 0);
        ClearSceneFieldBase();
    }
}

/// <summary>The caret of the text gadgets (fontsys_cursor.cpp): a rect3d quad (constructor 00685860; 0xFC; vtables 00AFC53C / 00AFC524 at +8 /
/// 00AFC520 at +0x10) with the scene it shows itself in at +0xF4 and its window at +0xF8. Only vt+4 differs from 00AFFB08 (00685930 -> 00685960);
/// Clone (006E2920) gives the 0xF4-byte quad. Port only.</summary>
public class EnbRect3DOwnedRenderObj : EnbRect3DRenderObj
{
    /// <summary>00B8FD0C: fontsys_cursor.cpp.</summary>
    private const uint File = 0x00B8FD0C;

    /// <summary>+0xF4: the scene, counted (00685A30 sets it, the destructor releases it).</summary>
    public IEnbSceneClass? FieldF4;
    /// <summary>+0xF8: the window whose interface layer it goes into, not counted.</summary>
    public IEnbLocalInterfaceOwner? FieldF8;

    /// <summary>00685860(window, unused) (RET 8; Ghidra starts it at 00685870), which nothing calls: retail has it inlined in 00685680(out,
    /// window) (cdecl; thunk 00407E64), the function that makes a caret (AllocateMemory(0xFC)). 006E2290 with the stack colour (0, 0x3F333333,
    /// 0x3DCCCCCD, 0.5) and rect (0, 0, 1, 1); +0xF4 0; +0xF8 = the window; the vtables; the sort level byte +0xF0 = 1 (a store, not vt+0x16C);
    /// the model's Bits &amp;= ~0x10.</summary>
    public EnbRect3DOwnedRenderObj(IEnbLocalInterfaceOwner? owner)
        : base(new Vector4(0f, BitConverter.Int32BitsToSingle(0x3F333333), BitConverter.Int32BitsToSingle(0x3DCCCCCD), 0.5f),
            new Vector4(0f, 0f, 1f, 1f))
    {
        FieldF4 = null;
        FieldF8 = owner;
        StaticSortLevel = 1;
        Model!.Bits &= ~(EnbMeshModelBits)0x10;
    }

    /// <summary>00976590's +0xF4 dword: this object's field takes the source's +0xF4 without a reference (its field when
    /// the source is one of these, else the 0 past a 0xF4-byte source).</summary>
    protected override void CopyDwordF4From(EnbInterfaceElementRenderObj source)
        => FieldF4 = source is EnbRect3DOwnedRenderObj owned ? owned.FieldF4 : null;

    /// <summary>The destructor 00685960: the vtables; with a scene (the static slot vt+0x40, 004629D0) the removal vt+0x38;
    /// +0xF8 0; +0xF4 released (vt+0 at a zero count) and 0; then 006E28F0 (the element's 009767F0).</summary>
    protected override void Destruct()
    {
        if (PeekScene() is not null) RemoveFromScene();
        FieldF8 = null;
        if (FieldF4 is not null)
        {
            FieldF4.ReleaseRef();
            FieldF4 = null;
        }
        base.Destruct();
    }

    /// <summary>00685A30(scene) (thunk 00419042, RET 4; raw): out of the scene it is in; the new one counted, then the old one
    /// released.</summary>
    public void SetCaretScene(IEnbSceneClass? scene)
    {
        if (PeekScene() is not null) RemoveFromScene();
        scene?.AddRef();
        FieldF4?.ReleaseRef();
        FieldF4 = scene;
    }

    /// <summary>00685DD0 (thunk 0041344E): out of its scene.</summary>
    public void Hide()
    {
        if (PeekScene() is not null) RemoveFromScene();
    }

    /// <summary>00685AB0(line, cursor, insert, centred) (thunk 00404962, RET 0x10; raw): nothing without a scene of its own; no line:
    /// reported (00B8FD04, line 0x4E). It goes into the scene, in its window's layer, when it is in none; one sort level in front of the
    /// line (at least 1). Its width is that of the character it stands on ('n' at the end) + 1, at least 2; its place is behind the text
    /// before the cursor, which starts at the line's place, half its whole width to the left when <paramref name="centred"/>, and half
    /// its height up for the style's +0x2C 0. Inserting it is a line of 2 under the character, else a block over it.
    /// <para>The text before the cursor is copied to the retail heap for that and freed. (Retail reports a line without a text at line 0x56; the
    /// port's always has one.)</para></summary>
    public unsafe void Place(EnbInterfaceTextElementRenderObj? line, int cursor, bool insert, bool centred)
    {
        if (FieldF4 is null) return;
        if (line is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B8FD04, File, 0x4E);
            return;
        }
        if (PeekScene() is null)
        {
            var sort = new EnbLocalInterfaceSort(FieldF8);
            AddToScene(FieldF4);
            sort.Close();
        }
        var text = line.Style.String08.Bytes;
        int level = line.GetStaticSortLevel() - 1;
        SetStaticSortLevel(level > 1 ? level : 1);

        // CopyCStringBounded 00401046: at most cursor + 1 characters and the 0; what lies behind a shorter text is not set.
        byte* before = (byte*)EnbRetailHeap.AllocateMemory((uint)(cursor + 2));
        int length = 0;
        for (; length < cursor + 1 && text[length] != 0; length++) before[length] = text[length];
        before[length] = 0;
        var font = line.Font!;
        byte at = before[cursor];
        int width = (int)EnbX87.Ftol(font.ScreenCharWidth(at != 0 ? at : 'n', 640f)) + 1;
        if (width < 2) width = 2;
        before[cursor] = 0;
        int left = (int)EnbX87.Ftol(font.ScreenTextWidth(new ReadOnlySpan<byte>(before, cursor + 1), 640f));
        float height = font.ScreenHeight(480f);
        line.GetTextPlace(out var place);
        if (centred) place.X -= (int)EnbX87.Ftol(font.ScreenTextWidth(text, 640f)) / 2;
        if (line.Style.Dword2C == 0) place.Y = (float)(height * 0.5f) + place.Y;
        float x = (float)left + place.X;
        SetRect(insert
            ? new Vector4(x, place.Y - (float)(height - 2f), (float)width, 2f)
            : new Vector4(x, place.Y, (float)width, height - 1f));
        EnbRetailHeap.FreeMemory(before);
    }
}

/// <summary>The screen quad (constructor 006E1AB0; 0xF4; vtables 00AFF894 / 00AFF87C at +8 / 00AFF878 at +0x10) on the
/// walled UI element: position and size in 0..1 of the screen, built in -1..1 view space. Slots that differ from
/// 00B12A44: vt+4 006E1F30 (the element's 009767F0), Class_ID 006DF960 (0x10009), and three new slots vt+0x1E8 006E21D0,
/// vt+0x1EC 006E20A0, vt+0x1F0 006E1F60. Port only.</summary>
public class EnbScreenRectRenderObj : EnbInterfaceElementRenderObj
{
    /// <summary>006E1AB0(colour, position, size): the element 00976320(4, 8); the vtables; the position and size each
    /// clamped (<see cref="EnbInterfaceElementGameHelpers.Clamp01"/>); X = (x + x) - 1, Y = 1 - (y + y), W = w + w, H = h
    /// + h (x87, each a single rounding); the white vertex material on pass 0; the shader 00C0118C &amp; 0xFFFFFFF7 | 7 on
    /// pass 0; the model's Bits |= 0x10; +0xE4 and +0xEC 0; with the +0xD8 byte clear 006B7230(0); the colour to block 0;
    /// four vertices with the UV set 0 entry (0, 0): (0, 0) (0051A4F0 inline), (0, -H), (W, 0), (W, -H) (006B71E0(0, 0,
    /// 0)), each appended (00976010); +0xE4 0; TransformSetMatrix3x4 00941C20 with the 3x4 (1, 0, 0, X; 0, 1, 0, Y; 0, 0,
    /// 1, 0) (every word written); the model's Bits |= 1, |= 2, |= 4.</summary>
    public EnbScreenRectRenderObj(in Vector4 colour, Vector2 position, Vector2 size) : base(4, 8)
    {
        float cx = EnbInterfaceElementGameHelpers.Clamp01(position.X);
        float cy = EnbInterfaceElementGameHelpers.Clamp01(position.Y);
        float sw = EnbInterfaceElementGameHelpers.Clamp01(size.X);
        float sh = EnbInterfaceElementGameHelpers.Clamp01(size.Y);
        float x = (cx + cx) - 1f;
        float y = 1f - (cy + cy);
        float h = sh + sh;
        float w = sw + sw;
        EnbInterfaceElementGameHelpers.SetWhiteVertexMaterial(this);
        EnbInterfaceElementGameHelpers.SetModelShader(Model!, (EnbBoxRenderObjClass.PresetShaderC0118C & 0xFFFFFFF7u) | 7u, 0);
        Model!.Bits |= (EnbMeshModelBits)0x10;
        FieldE4 = 0;
        FieldEC = 0;
        if (ColourFlags[0] == 0) EnbInterfaceElementGameHelpers.FillBlockColour(this, 0);
        Colours[0].X = colour.X;
        Colours[0].Y = colour.Y;
        Colours[0].Z = colour.Z;
        Colours[0].W = colour.W;
        SetNextVertexPosition(0f, 0f, 0f);
        var uv = EnbInterfaceElementGameHelpers.GetUVArray(Model!.Material!, 0, true)!;
        uv[FieldE0].X = 0f;
        uv[FieldE0].Y = 0f;
        AppendVertex();
        float negH = -h;
        SetNextVertexPosition(0f, negH, 0f);
        EnbInterfaceElementGameHelpers.SetNextVertexUV(this, 0f, 0f, 0);
        AppendVertex();
        SetNextVertexPosition(w, 0f, 0f);
        EnbInterfaceElementGameHelpers.SetNextVertexUV(this, 0f, 0f, 0);
        AppendVertex();
        SetNextVertexPosition(w, negH, 0f);
        EnbInterfaceElementGameHelpers.SetNextVertexUV(this, 0f, 0f, 0);
        AppendVertex();
        FieldE4 = 0;
        var m = new EnbMatrix3D
        {
            M11 = 1f, M12 = 0f, M13 = 0f, M14 = x,
            M21 = 0f, M22 = 1f, M23 = 0f, M24 = y,
            M31 = 0f, M32 = 0f, M33 = 1f, M34 = 0f,
        };
        base.SetTransform(in m);
        Model!.Bits |= (EnbMeshModelBits)1;
        Model!.Bits |= (EnbMeshModelBits)2;
        Model!.Bits |= (EnbMeshModelBits)4;
    }

    /// <summary>Class_ID 006DF960: 0x10009.</summary>
    public override int GetClassId() => 0x10009;

    /// <summary>vt+0x1E8 = 006E21D0(colour): vt+0x1E0(i, colour, 0) for the vertices 0..3; the model's Bits |= 1, |= 2,
    /// |= 4.</summary>
    public virtual void SetColour(Vector4 colour)
    {
        SetVertexColour(0, colour, 0);
        SetVertexColour(1, colour, 0);
        SetVertexColour(2, colour, 0);
        SetVertexColour(3, colour, 0);
        Model!.Bits |= (EnbMeshModelBits)1;
        Model!.Bits |= (EnbMeshModelBits)2;
        Model!.Bits |= (EnbMeshModelBits)4;
    }

    /// <summary>vt+0x1EC = 006E20A0(size): W = w + w and -(h + h) (FCHS) of the clamped size; vt+0x1D8(1, 0, -H, 0),
    /// vt+0x1D8(2, W, 0, 0), vt+0x1D8(3, W, -H, 0); the model's Bits |= 1, |= 2, |= 4.</summary>
    public virtual void SetSize(Vector2 size)
    {
        float sw = EnbInterfaceElementGameHelpers.Clamp01(size.X);
        float w = sw + sw;
        float sh = EnbInterfaceElementGameHelpers.Clamp01(size.Y);
        float negH = -(sh + sh);
        SetVertexPosition(1, 0f, negH, 0f);
        SetVertexPosition(2, w, 0f, 0f);
        SetVertexPosition(3, w, negH, 0f);
        Model!.Bits |= (EnbMeshModelBits)1;
        Model!.Bits |= (EnbMeshModelBits)2;
        Model!.Bits |= (EnbMeshModelBits)4;
    }

    /// <summary>vt+0x1F0 = 006E1F60(position): the 3x4 (1, 0, 0, (x + x) - 1; 0, 1, 0, 1 - (y + y); 0, 0, 1,
    /// 0) of the clamped position (every word written) through vt+0x50.</summary>
    public virtual void SetScreenPosition(Vector2 position)
    {
        float cx = EnbInterfaceElementGameHelpers.Clamp01(position.X);
        float cy = EnbInterfaceElementGameHelpers.Clamp01(position.Y);
        var m = new EnbMatrix3D
        {
            M11 = 1f, M12 = 0f, M13 = 0f, M14 = (cx + cx) - 1f,
            M21 = 0f, M22 = 1f, M23 = 0f, M24 = 1f - (cy + cy),
            M31 = 0f, M32 = 0f, M33 = 1f, M34 = 0f,
        };
        SetTransform(in m);
    }
}
