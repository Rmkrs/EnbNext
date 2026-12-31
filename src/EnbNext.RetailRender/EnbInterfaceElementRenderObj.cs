using EnbNext.RetailMath;
using System.Numerics;

namespace EnbNext.RetailRender;

/// <summary>The UI element render object 00976320 (0xF4; vtables 00B12A44 / 00B12A30 at +8 / 00B12A2C at +0x10) on the
/// render-object base 00941880: a 2D renderer / dynamic mesh model (009750B0) at +0x8C, two slot arrays of four ids
/// (+0x90..+0x9C, +0xA4..+0xB0) each followed by four bytes (+0xA0..+0xA3, +0xB4..+0xB7), two 4-float colour blocks
/// (+0xB8..+0xD7) with their bytes +0xD8 / +0xD9, the polygon count +0xDC, +0xE0..+0xEC and the static sort level byte
/// +0xF0. Slots: Clone 00976880, Class_ID 007B30B0 (9), Get_Num_Polys 0067E910, Render 00975E30, vt+0xF8 006857C0,
/// vt+0xFC 00685800, vt+0x148 0067E8A0, vt+0x168 0067E950, vt+0x16C 0067E970. The vtable has 0x7A slots (vt+0 ..
/// vt+0x1E4; every game copy of it, 00AFFB08 / 00AFC53C, ends there): the words after vt+0x1E4 (0097B670, 0097B5A0, ...)
/// are the next vtable, 00B12C2C (the four-byte SimpleDynVecClass, <see cref="EnbSimpleDynVecClass{T}"/>), not slots of
/// this one. The game classes on it (rect3d.cpp 006E2290, vtable 00AFFB08; its subclass 00685860, vtable 00AFC53C,
/// which extends it past +0xF4; 006E1AB0, vtable 00AFF894) are on the Engine side (EnbRect3DRenderObj.cs).</summary>
public partial class EnbInterfaceElementRenderObj : EnbRenderObjClass
{
    /// <summary>+0x8C: the 0x84-byte dynamic mesh model (009750B0), owned by reference.</summary>
    public EnbRender2DClass Model;
    /// <summary>+0x90..+0x9C: four ids, -1 when empty.</summary>
    public EnbInline4<int> SlotIds90;
    /// <summary>+0xA0..+0xA3: a byte per id of +0x90.</summary>
    public EnbInline4<byte> SlotBytesA0;
    /// <summary>+0xA4..+0xB0: four ids, -1 when empty.</summary>
    public EnbInline4<int> SlotIdsA4;
    /// <summary>+0xB4..+0xB7: a byte per id of +0xA4.</summary>
    public EnbInline4<byte> SlotBytesB4;
    /// <summary>+0xB8..+0xC7 and +0xC8..+0xD7: the two colour blocks (all 1.0 at construction).</summary>
    public EnbInline2<Vector4> Colours;
    /// <summary>+0xD8..+0xDB: the colour blocks' bytes (+0xD8 / +0xD9; the constructor leaves +0xDA / +0xDB as the
    /// allocation holds them, 0 here; the copy carries all four).</summary>
    public EnbInline4<byte> ColourFlags;
    /// <summary>+0xDC: the polygon count (Get_Num_Polys 0067E910).</summary>
    public int NumPolys;
    /// <summary>+0xE0 (0067E930 reads it).</summary>
    public int FieldE0;
    /// <summary>+0xE4.</summary>
    public int FieldE4;
    /// <summary>+0xE8.</summary>
    public int FieldE8;
    /// <summary>+0xEC.</summary>
    public int FieldEC;
    /// <summary>+0xF0: the static sort level byte (signed: Render reads it with MOVSX). +0xF1..+0xF3 are padding that
    /// the copy's dword moves carry and nothing reads.</summary>
    public sbyte StaticSortLevel;
    /// <summary>Not retail's: its node in <see cref="EnbUiLayeredSortList.RenderObjMap"/>, made when it is first in one.</summary>
    internal EnbStlHashMapNode<EnbRenderObjClass, EnbUiSortSubList>? UiSortNode;

    /// <summary>00976320(maxPolygons, maxVertices): the base 00941880; +0x8C and +0xDC..+0xEC 0, +0xF0 0; the vtables;
    /// four passes from the top: +0xB4 + i = 0, +0xA4 + 4i = -1, +0xA0 + i = 0, +0x90 + 4i = -1 (i = 3..0); two passes
    /// up: +0xD8 + i = 0 and the block at +0xB8 + 0x10i = (1, 1, 1, 1); then a new 009750B0(maxPolygons, maxVertices) at
    /// +0x8C.</summary>
    public EnbInterfaceElementRenderObj(int maxPolygons, int maxVertices)
    {
        Model = default;
        NumPolys = 0;
        FieldE0 = 0;
        FieldE4 = 0;
        FieldE8 = 0;
        FieldEC = 0;
        StaticSortLevel = 0;
        for (int i = 3; i >= 0; i--)
        {
            SlotBytesB4[i] = 0;
            SlotIdsA4[i] = -1;
            SlotBytesA0[i] = 0;
            SlotIds90[i] = -1;
        }
        for (int i = 0; i < 2; i++)
        {
            ColourFlags[i] = 0;
            Colours[i] = new Vector4(1f, 1f, 1f, 1f);
        }
        Model = new EnbRender2DClass(maxPolygons, maxVertices);
    }

    /// <summary>00976590(source): the base copy 00941970; +0x8C 0; +0xDC..+0xEC and the byte +0xF0 copied; the vtables;
    /// then four passes from the top (i = 3..0), each in the asm order: the byte +0xB4 + i, the id +0xA4 + 4i, the byte
    /// +0xA0 + i, the id +0x90 + 4i, the byte +0xD8 + i, and the four dwords at +0xB8 + 0x10i (the last pass the first
    /// colour block, i = 1 the second, i = 2 the colour bytes and +0xDC..+0xE4, i = 3 +0xE8..+0xF4); then two passes up:
    /// the byte +0xD8 + i and the colour block i. Last a new 00975230 copy of the source's model at +0x8C. The dword +0xF4
    /// lies past a 0xF4-byte element: its read is the allocator tail (0) and its write lands outside the element; the game
    /// subclass 00685860 holds a field there (<see
/// cref="CopyDwordF4From"/>).</summary>
    public EnbInterfaceElementRenderObj(EnbInterfaceElementRenderObj source) : base(source)
    {
        Model = default;
        NumPolys = source.NumPolys;
        FieldE0 = source.FieldE0;
        FieldE4 = source.FieldE4;
        FieldE8 = source.FieldE8;
        FieldEC = source.FieldEC;
        StaticSortLevel = source.StaticSortLevel;
        for (int i = 3; i >= 0; i--)
        {
            SlotBytesB4[i] = source.SlotBytesB4[i];
            SlotIdsA4[i] = source.SlotIdsA4[i];
            SlotBytesA0[i] = source.SlotBytesA0[i];
            SlotIds90[i] = source.SlotIds90[i];
            ColourFlags[i] = source.ColourFlags[i];
            int at = 0xB8 + 0x10 * i;
            for (int k = 0; k < 0x10; k += 4) CopyDword(at + k, source);
        }
        for (int i = 0; i < 2; i++)
        {
            ColourFlags[i] = source.ColourFlags[i];
            Colours[i] = new Vector4(source.Colours[i].X, source.Colours[i].Y, source.Colours[i].Z, source.Colours[i].W);
        }
        Model = new EnbRender2DClass(source.Model!);
    }

    /// <summary>One dword of 00976590's first copy loop, by its offset (+0xB8..+0xF4).</summary>
    private void CopyDword(int offset, EnbInterfaceElementRenderObj source)
    {
        switch (offset)
        {
            case 0xB8: Colours[0].X = source.Colours[0].X; break;
            case 0xBC: Colours[0].Y = source.Colours[0].Y; break;
            case 0xC0: Colours[0].Z = source.Colours[0].Z; break;
            case 0xC4: Colours[0].W = source.Colours[0].W; break;
            case 0xC8: Colours[1].X = source.Colours[1].X; break;
            case 0xCC: Colours[1].Y = source.Colours[1].Y; break;
            case 0xD0: Colours[1].Z = source.Colours[1].Z; break;
            case 0xD4: Colours[1].W = source.Colours[1].W; break;
            case 0xD8: for (int b = 0; b < 4; b++) ColourFlags[b] = source.ColourFlags[b]; break;
            case 0xDC: NumPolys = source.NumPolys; break;
            case 0xE0: FieldE0 = source.FieldE0; break;
            case 0xE4: FieldE4 = source.FieldE4; break;
            case 0xE8: FieldE8 = source.FieldE8; break;
            case 0xEC: FieldEC = source.FieldEC; break;
            case 0xF0: StaticSortLevel = source.StaticSortLevel; break;
            case 0xF4: CopyDwordF4From(source); break;
        }
    }

    /// <summary>The dword at +0xF4 as 00976590 copies it from the source into this object: past a 0xF4-byte element the
    /// write lands outside it and nothing of the element changes. A subclass with a field at +0xF4 takes the source's
    /// +0xF4 (its field when the source has one, else the allocator tail's 0 past a 0xF4-byte source), as a raw dword
    /// move (no reference added).</summary>
    protected virtual void CopyDwordF4From(EnbInterfaceElementRenderObj source) { }

    /// <summary>The destructor 00976400: the vtables; the model (+0x8C) released (its vt+0 at a zero count), +0x8C 0; then
    /// the render-object base destructor (the hook, the multi-list nodes).</summary>
    protected override void Destruct()
    {
        if (!Model.IsNull) Model.ReleaseRef();
        Model = default;
        base.Destruct();
    }

    /// <summary>Clone 00976880: a new 0xF4-byte element by the copy 00976590.</summary>
    public override EnbRenderObjClass Clone() => new EnbInterfaceElementRenderObj(this);

    /// <summary>Class_ID 007B30B0: 9.</summary>
    public override int GetClassId() => 9;

    /// <summary>Get_Num_Polys 0067E910: +0xDC.</summary>
    public override int GetNumPolys() => NumPolys;

    /// <summary>Render 00975E30(rinfo): nothing unless Is_Not_Hidden_At_All (vt+0x174) and +0xDC is not 0. With
    /// static-sort admission (00BFAE50) and a level (+0xF0, MOVSX) the element goes to the static-sort list (00919000) and
    /// returns. Otherwise the camera (rinfo +0) projection update (00944EB0) and the bounding box (vt+0xF4) tested by
    /// 008E2000 against its frustum (+0xC8): 1 (outside) draws nothing. Else the world cache 00BFFE4C = the transform
    /// (+0x1C..+0x48) rows into columns, translation in row 4, column 4 (0, 0, 0, 1), dirty = (dirty &amp; ~0x40000) | 1,
    /// then the model's Render 00975480. Each of the twelve entries passes through exactly one x87 FLD / FSTP pair on its
    /// way (the rest are MOVs; 00975EB8..00975FDE), so a signalling NaN arrives quieted (EnbX87.FldFstp); every other
    /// value is bit-exact.</summary>
    public override void Render(ref EnbRenderInfoClass rinfo)
    {
        if (!IsNotHiddenAtAll()) return;
        if (NumPolys == 0) return;
        if (EnbWW3D.StaticSortAdmissionEnabled && StaticSortLevel != 0)
        {
            EnbWW3D.StaticSortList!
                .Add(this, (uint)(int)StaticSortLevel);
            return;
        }
        var camera = rinfo.Camera;
        camera.UpdateProjection();
        if (camera.Frustum.TestBox(GetBoundingBox()) == 1) return;
        ref readonly var t = ref Transform;
        var world = new Matrix4x4(
            Fld(t.M11), Fld(t.M21), Fld(t.M31), 0f,
            Fld(t.M12), Fld(t.M22), Fld(t.M32), 0f,
            Fld(t.M13), Fld(t.M23), Fld(t.M33), 0f,
            Fld(t.M14), Fld(t.M24), Fld(t.M34), 1f);
        var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
        dx8.SetWorldTransform(world);
        Model!.Render(dx8);
    }

    /// <summary>One x87 FLD / FSTP pair: a signalling NaN comes out quiet.</summary>
    private static float Fld(float v) => BitConverter.Int32BitsToSingle(EnbX87.FldFstp(BitConverter.SingleToInt32Bits(v)));

    /// <summary>vt+0xF8 = 006857C0(out sphere): without Bits 0x2000 (bounds valid) the model's bounds over the counts in
    /// use first (its vt+0x14 009753D0 with no positions); then the model's sphere (0092A8E0).</summary>
    public override void GetObjectSphere(ref EnbSphereClass sphere)
    {
        if ((Bits & EnbRenderObjBits.BoundsValid) == 0) Model!.ComputeDynamicBounds(default);
        sphere = Model!.GetSphere();
    }

    /// <summary>vt+0xFC = 00685800(out box): as vt+0xF8, then the model's box (0092A840).</summary>
    public override void GetObjectBox(ref EnbAABoxClass box)
    {
        if ((Bits & EnbRenderObjBits.BoundsValid) == 0) Model!.ComputeDynamicBounds(default);
        box = Model!.GetBox();
    }

    /// <summary>vt+0x148 = 0067E8A0: the model's material info (+0x80) with a reference added when there is one.</summary>
    public override EnbMaterialInfoClass GetMaterialInfo()
    {
        var model = Model!;
        var info = model.MaterialInfo;
        if (!info.IsNull) info.AddRef();
        return model.MaterialInfo;
    }

    /// <summary>0067E8D0(info): the model's material info (+0x80) released, the new one stored and its count raised (no
    /// test on the new one).</summary>
    public void SetMaterialInfo(EnbMaterialInfoClass info)
    {
        var model = Model!;
        if (!model.MaterialInfo.IsNull) model.MaterialInfo.ReleaseRef();
        model.MaterialInfo = info;
        info.AddRef();
    }

    /// <summary>vt+0x1CC = 0067E930: +0xE0 (the vertices appended).</summary>
    public virtual int GetFieldE0() => FieldE0;

    /// <summary>vt+0x168 = 0067E950: the static sort level +0xF0, sign-extended.</summary>
    public override int GetStaticSortLevel() => StaticSortLevel;

    /// <summary>vt+0x16C = 0067E970(level): +0xF0 = the level's low byte; a non-zero level clears the model's Bits
    /// 0x10.</summary>
    public override void SetStaticSortLevel(int level)
    {
        StaticSortLevel = unchecked((sbyte)level);
        if (level != 0) Model!.Bits &= ~(EnbMeshModelBits)0x10;
    }

    /// <summary>vt+0x1D0 = 0067E9A0 (0067E9B0 is inside it): the model's Bits |= 1, |= 2, |= 4 (three read-modify-writes); the model
    /// reset 00975400; the model's +0x74 / +0x78 0; its Bits &amp;= ~0x10; +0xDC and +0xE0 0; four passes from the top (i = 3..0):
    /// +0xA4 + 4i = -1, +0x90 + 4i = -1, +0xA0 + i = 0. The bytes +0xB4.. stay.</summary>
    public virtual void ResetElement()
    {
        Model!.Bits |= (EnbMeshModelBits)1;
        Model!.Bits |= (EnbMeshModelBits)2;
        Model!.Bits |= (EnbMeshModelBits)4;
        Model!.Reset();
        var model = Model!;
        model.DynamicPolygonCount = 0;
        model.DynamicVertexCount = 0;
        Model!.Bits &= ~(EnbMeshModelBits)0x10;
        NumPolys = 0;
        FieldE0 = 0;
        for (int i = 3; i >= 0; i--)
        {
            SlotIdsA4[i] = -1;
            SlotIds90[i] = -1;
            SlotBytesA0[i] = 0;
        }
        TellBuiltAnew();
    }

    /// <summary>Not in retail, and null until something has thrown: this element has got new contents, so one that rests after faults is tried again.</summary>
    public static Action<EnbRenderObjClass>? BuiltAnew;

    protected void TellBuiltAnew() => BuiltAnew?.Invoke(this);
}
