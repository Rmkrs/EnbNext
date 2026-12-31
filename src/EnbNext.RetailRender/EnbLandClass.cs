using EnbNext.Assets;

namespace EnbNext.RetailRender;

/// <summary>LandClass (0x1228 bytes; vtables 00AE8994 / 00AE897C at +8 / 00AE8978 at +0x10; constructor 00468E90 over
/// RenderTransformBaseCtor 00941880): a sector's terrain, made by 0046A3A0 and set up from its land ini by
/// 004691D0.</summary>
public sealed partial class EnbLandClass : EnbRenderObjClass
{
    /// <summary>The default shader InitializeLineRenderableMaterial 0046C620 writes.</summary>
    public const uint DefaultShader = 0x8441B;
    /// <summary>DAT_00C01140, which its static initializer 0093B240 sets to 0x9441B.</summary>
    public const uint PresetShaderC01140 = 0x9441B;

    /// <summary>+0x8C.</summary>
    public uint Field8C;
    /// <summary>+0x90: the height field 004634F0 makes.</summary>
    public EnbLandHeightField? HeightField;
    /// <summary>+0x94..+0xA4: per level 0..4 the strip index buffer 00478240 makes (cleared by the constructor's loop).</summary>
    public readonly EnbIndexBufferClass?[] StripIndexBuffers = new EnbIndexBufferClass?[5];
    /// <summary>+0xA8..+0xB8: per level the strip index count, (q + 2) * q * 2 - 2 with q = (n - 1) / (1 &lt;&lt; level).</summary>
    public readonly int[] StripIndexCounts = new int[5];
    /// <summary>+0xBC..+0xCC: per level 1..4 the edge index buffer 00478240 makes (cleared by the constructor's loop).</summary>
    public readonly EnbIndexBufferClass?[] EdgeIndexBuffers = new EnbIndexBufferClass?[5];
    /// <summary>+0xD0..+0xE0: per level 1..4 the edge index count, q * 12.</summary>
    public readonly int[] EdgeIndexCounts = new int[5];
    /// <summary>+0xE4: (height field size * 2 - 1) floats (a block of size * 8 - 4 bytes); 0046EF60 writes 1 / (i + 1).</summary>
    public float[]? FieldE4;
    /// <summary>+0xE8: [GENERAL] HASSEA.</summary>
    public bool HasSea;
    /// <summary>+0xEC: the height field's shift (+0x1C) minus +0xF8.</summary>
    public int PatchShift;
    /// <summary>+0xF0: 1 &lt;&lt; +0xEC, the samples a patch spans.</summary>
    public int PatchSpan;
    /// <summary>+0xF4: +0xF0 + 1.</summary>
    public int PatchVertsPerSide;
    /// <summary>+0xF8: 008C8F60(+0xFC).</summary>
    public int PatchGridShift;
    /// <summary>+0xFC: [LAND] Patch_Grid_Width (16).</summary>
    public uint PatchGridWidth;
    /// <summary>+0x100: +0xFC &gt;&gt; 1.</summary>
    public uint PatchGridHalf;
    /// <summary>+0x104: +0xFC * +0xFC.</summary>
    public uint PatchCount;
    /// <summary>+0x108: +0xFC - 1.</summary>
    public uint PatchGridMask;
    /// <summary>+0x10C: -999999 (0xFFF0BDC1).</summary>
    public int Field10C = -999999;
    /// <summary>+0x110: -999999 (0xFFF0BDC1).</summary>
    public int Field110 = -999999;
    /// <summary>+0x114.</summary>
    public uint Field114;
    /// <summary>+0x118 / +0x11C: two blank textures (0094B240: the field size, format 7 or 2, one level, pool 0), filters
    /// +0x5C = +0x58 = 2, 0094CA20(0).</summary>
    public readonly EnbTextureClass?[] Textures118 = new EnbTextureClass?[2];
    /// <summary>+0x120: a blank texture (0094B240: the field size, format 7 or 2, one level, pool 2).</summary>
    public EnbTextureClass? Texture120;
    /// <summary>+0x124: the DETAIL_MAP texture (asset manager vt+0x30 Get_Texture(name, 0, 0, 1)).</summary>
    public EnbTextureClass? DetailTexture;
    /// <summary>+0x128: the vertex material 0092E8D0 (+0x6C = 1, +0x60 = 0).</summary>
    public EnbVertexMaterialClass? VertexMaterial;
    /// <summary>+0x12C: the land shader (0x8441B, then the bits 004691D0 sets).</summary>
    public uint Shader = DefaultShader;
    /// <summary>+0x130: +0x104 patch pointers (0x30-byte patches 00474530 makes), cleared by 004691D0.</summary>
    public EnbLandPatch?[]? Patches;
    /// <summary>+0x134: the display depth is below 17 (16-bit textures).</summary>
    public bool SixteenBitDisplay;
    /// <summary>+0x135.</summary>
    public bool Field135;
    /// <summary>+0x136: 1 (the graphics options pass 00514480 sets it to 1 too).</summary>
    public bool Field136 = true;
    /// <summary>+0x137.</summary>
    public bool Field137;
    /// <summary>+0x138: 1.</summary>
    public bool Field138 = true;
    /// <summary>+0x13C: [LAND] LIGHTMAP_CHUNK (8).</summary>
    public int LightmapChunk;
    /// <summary>+0x140 + 8 * pass + 4 * stage: the sea swatch's whole-pass textures (009466A0, referenced); cleared by the
    /// constructor's two-pass loop.</summary>
    public readonly EnbTextureClass?[] SeaTextures = new EnbTextureClass?[4];
    /// <summary>+0x150 / +0x154: the sea swatch's pass shaders (0x8441B until the swatch sets them).</summary>
    public readonly uint[] Shaders150 = [DefaultShader, DefaultShader];
    /// <summary>+0x158 / +0x15C: the sea swatch's pass vertex materials (referenced).</summary>
    public readonly EnbVertexMaterialClass?[] SeaVertexMaterials = new EnbVertexMaterialClass?[2];
    /// <summary>+0x160: [SEA] SEA_LEVEL (0.0).</summary>
    public float SeaLevel;
    /// <summary>+0x164 / +0x168 / +0x16C / +0x170: [SEA] DETAIL_SCALE, DETAIL_SCALE2..4 (1.0; the constructor's loop sets
    /// them to 1.0 too).</summary>
    public readonly float[] SeaDetailScales = [1f, 1f, 1f, 1f];
    /// <summary>+0x174: the sea swatch's pass count, at most 2.</summary>
    public int SeaPassCount;
    /// <summary>+0x178: the decorations' texture (0047A2F0: the first ".d" mesh's material info texture 0, referenced).</summary>
    public EnbTextureClass? DecorationTexture;
    /// <summary>+0x17C: DAT_00C01140; 0047A2F0: the first ".d" mesh's pass 0 shader (00946FD0).</summary>
    public uint Shader17C = PresetShaderC01140;
    /// <summary>+0x180: 0047A2F0: the first ".d" mesh's vertex material 0 (referenced).</summary>
    public EnbVertexMaterialClass? DecorationMaterial;
    /// <summary>+0x184: DAT_00C01140; 0047A2F0: the first ".s" mesh's pass 0 shader (00946FD0).</summary>
    public uint Shader184 = PresetShaderC01140;
    /// <summary>+0x188: 0047A2F0: the first ".s" mesh's vertex material 0 (referenced).</summary>
    public EnbVertexMaterialClass? DecorationMaterialS;
    /// <summary>+0x18C: +0x104 patch slots of 0x28 bytes (constructor 0040CCD4 -> 00474990, destructor 00403A17 ->
    /// 004749D0), the count stored before the first.</summary>
    public EnbLandPatchSlot[]? PatchSlots;
    /// <summary>+0x190: 0047A2F0 built the ".d" decorations.</summary>
    public bool Field190;
    /// <summary>+0x191: 0047A2F0 built the ".s" decorations.</summary>
    public bool Field191;
    /// <summary>+0x192: 1.</summary>
    public bool Field192 = true;
    /// <summary>+0x194: the lightmap thread's handle (0046DDD0 starts it with CreateThread on 0046D880); 0046D900 waits on it
    /// (WaitForSingleObject, INFINITE) and clears it.</summary>
    public System.Threading.Thread? LightmapThread;
    /// <summary>+0x198 / +0x19C / +0x1A0: 0.5.</summary>
    public readonly float[] Field198 = [0.5f, 0.5f, 0.5f];
    /// <summary>+0x1A4.</summary>
    public float Field1A4;
    /// <summary>+0x1A8.</summary>
    public float Field1A8;
    /// <summary>+0x1AC: 1.0.</summary>
    public float Field1AC = 1f;
    /// <summary>+0x1B0.</summary>
    public float Field1B0;
    /// <summary>+0x1B4: 0x3D4CCCCD (0.05).</summary>
    public float Field1B4 = BitConverter.Int32BitsToSingle(0x3D4CCCCD);
    /// <summary>+0x1B8: 0x3DCCCCCD (0.1).</summary>
    public float Field1B8 = BitConverter.Int32BitsToSingle(0x3DCCCCCD);
    /// <summary>+0x1BC: 0x3DCCCCCD (0.1).</summary>
    public float Field1BC = BitConverter.Int32BitsToSingle(0x3DCCCCCD);
    /// <summary>+0x1C0: 0.5.</summary>
    public float Field1C0 = 0.5f;
    /// <summary>+0x1C4: 1.</summary>
    public bool Field1C4 = true;
    /// <summary>+0x1C8..+0x1DC (six dwords).</summary>
    public readonly uint[] Field1C8 = new uint[6];
    /// <summary>+0x1E0.</summary>
    public bool Field1E0;
    /// <summary>+0x1E4: a block of height field count (+0x24) bytes.</summary>
    public byte[]? Field1E4;
    /// <summary>+0x1E8: a block of count * 2 bytes.</summary>
    public byte[]? Field1E8;
    /// <summary>+0x1EC: a block of count * 2 bytes.</summary>
    public byte[]? Field1EC;
    /// <summary>+0x1F0: a block of count bytes.</summary>
    public byte[]? Field1F0;
    /// <summary>+0x1F4: a block of count bytes.</summary>
    public byte[]? Field1F4;
    /// <summary>+0x1F8: a block of count bytes.</summary>
    public byte[]? Field1F8;
    /// <summary>+0x1FC..+0xDFC: 0x100 entries of 12 bytes (three floats each), written whole by the lightmap load
    /// 0046EB60 and save 0046ECF0; the compute's 0046F120 copies them from 00AE8BC0.</summary>
    public readonly float[] Field1FC = new float[0x300];
    /// <summary>+0xDFC (word).</summary>
    public ushort FieldDFC;
    /// <summary>+0xDFE (word).</summary>
    public ushort FieldDFE;
    /// <summary>+0xE00.</summary>
    public uint FieldE00;
    /// <summary>+0xE04: 1.</summary>
    public bool FieldE04 = true;
    /// <summary>+0xE08: 0046C730's 1.0 / (2 * ceil(+0x1B4 * 65535 / (pi / 2))), the blend scale of 0046CAE0.</summary>
    public float FieldE08;
    /// <summary>+0xE0C..+0x120C: 0x100 packed colours (0046C730: each +0x1FC entry lit by the light block).</summary>
    public readonly uint[] FieldE0C = new uint[0x100];
    /// <summary>+0x120C: a block of count * 4 bytes.</summary>
    public byte[]? Field120C;
    /// <summary>+0x1210: the colour map's RGB bytes.</summary>
    public byte[]? ColorMapRgb;
    /// <summary>+0x1214: the colour map's alpha bytes of a 32-bit map.</summary>
    public byte[]? ColorMapAlpha;
    /// <summary>+0x121C / +0x1220 / +0x1224: the projector vector (first, last, end of storage; +0x1218 its allocator
    /// byte), reference-counted TexProject pointers: 004788B0 empties it, 004786A0 appends one.</summary>
    public readonly EnbStdVector<EnbTexProjectClass?> Projectors = new();

    /// <summary>004788B0 (fastcall): erase(first, last): each pointer from first to last, when not null, released
    /// (+0xD0 - 1, the destructor vt+0 of +0xCC at 0) and zeroed; then last = first.</summary>
    public void ClearProjectors()
    {
        ReleaseProjectors();
        Projectors.Erase(0, Projectors.Count);
    }

    // The loop of 004788B0 and 0047D8E0: each pointer that is not null released and zeroed.
    private void ReleaseProjectors()
    {
        foreach (ref var slot in Projectors.AsWritableSpan())
        {
            slot?.ReleaseRef();
            slot = null;
        }
    }

    /// <summary>004786A0(&amp;pointer) (thiscall, RET 4): push_back: with room the pointer copied in at last with a
    /// reference (0047E440); without, storage of max(count, 1) + count pointers, the old ones copied over (0047F0E0, a
    /// reference each) and released (0047D8E0), the new one appended the same way.</summary>
    public void AddProjector(EnbTexProjectClass? projector)
    {
        projector?.AddRef();
        Projectors.PushBack(projector);
    }

    /// <summary>The LandClass destructor 0046A480 (vt+4 = 004691A0 through thunk 0040B749 runs it, then FreeMemory with
    /// the flag): the vtables 00AE8994 / 00AE897C / 00AE8978; the lightmap thread +0x194 waited on (WaitForSingleObject,
    /// INFINITE; the handle is not cleared); +0x118, +0x11C, +0x120, +0x124 and the vertex material +0x128 released (+4 -
    /// 1, vt+0 at 0) and zeroed, then +0x178, +0x180 and +0x188; with HASSEA (+0xE8) per sea pass 0..1: the pass vertex
    /// material +0x158 + 4 * pass, then the pass textures +0x140 + 8 * pass and +0x144 + 8 * pass; with the patch array
    /// +0x130, from patch +0x104 - 1 down to 0 each patch's 00474560 (its vertex buffer +0 released and zeroed),
    /// FreeMemory and the entry zeroed; the patch slots +0x18C through the eh vector destructor iterator 00A26564(slots,
    /// 0x28, count, 00403A17 -> 004749D0: last slot first, each releasing +0, +4, +8, +0xC in turn), the block freed and
    /// +0x18C = 0; for level 4 down to 0 the strip index buffer +0x94 + 4 * level released and zeroed and, above level 0,
    /// the edge index buffer +0xBC + 4 * level; FreeMemory of +0xE4, +0x1E4, +0x1E8, +0x1EC, +0x1F0, +0x1F4, +0x1F8,
    /// +0x120C, +0x1210, +0x1214 and +0x130 (not zeroed; the managed arrays stay as they are); the height field +0x90:
    /// 00463790 (FreeMemory of its +4 heights, +4 = 0), then FreeMemory; 00466F10 (the displacement object DAT_00BDC0D8
    /// deleted through its vt+0(1) and the global zeroed); the projector vector destroyed (each non-null pointer released
    /// through +0xCC / +0xD0 and zeroed, as 0047D8E0 does, then the storage freed and first / last / end = 0); the
    /// members' own destructors +0x188, +0x180, +0x178 (null by now); then the RenderObjClass destructor (the hook +0x88,
    /// 009D0F50).</summary>
    protected override void Destruct()
    {
        LightmapThread?.Join();
        ReleaseAndClear(ref Textures118[0]);
        ReleaseAndClear(ref Textures118[1]);
        ReleaseAndClear(ref Texture120);
        ReleaseAndClear(ref DetailTexture);
        ReleaseAndClear(ref VertexMaterial);
        ReleaseAndClear(ref DecorationTexture);
        ReleaseAndClear(ref DecorationMaterial);
        ReleaseAndClear(ref DecorationMaterialS);
        if (HasSea)
        {
            for (int pass = 0; pass < 2; pass++)
            {
                ReleaseAndClear(ref SeaVertexMaterials[pass]);
                ReleaseAndClear(ref SeaTextures[pass * 2]);
                ReleaseAndClear(ref SeaTextures[pass * 2 + 1]);
            }
        }
        if (Patches is { } patches)
        {
            for (uint i = PatchCount; i-- != 0;)
            {
                if (patches[i] is { } patch)
                {
                    ReleaseAndClear(ref patch.Vertices);
                    patches[i] = null;
                }
            }
        }
        if (PatchSlots is { } slots)
        {
            for (int i = slots.Length; i-- != 0;)
            {
                var refs = slots[i].Refs;
                for (int k = 0; k < 4; k++)
                {
                    (refs[k] as EnbRefCountClass)?.ReleaseRef();
                    refs[k] = null;
                }
            }
            PatchSlots = null;
        }
        for (int level = 4; level >= 0; level--)
        {
            ReleaseAndClear(ref StripIndexBuffers[level]);
            if (level != 0) ReleaseAndClear(ref EdgeIndexBuffers[level]);
        }
        if (HeightField is { } field) field.Heights = [];
        EnbLandDisplacement.DestroyCurrent();
        DestroyProjectorVector();
        ReleaseAndClear(ref DecorationMaterialS);
        ReleaseAndClear(ref DecorationMaterial);
        ReleaseAndClear(ref DecorationTexture);
        base.Destruct();
    }

    /// <summary>The projector vector's destructor inside 0046A480 (0046A7D6..0046A828): 0047D8E0's loop inline over
    /// first..last (each non-null pointer: +0xD0 - 1, at 0 the destructor vt+0 of +0xCC, then zeroed), the storage
    /// freed, first = last = end = 0.</summary>
    private void DestroyProjectorVector()
    {
        ReleaseProjectors();
        Projectors.Tidy();
    }

    /// <summary>The inline release of 0046A480: when set, +4 - 1 and vt+0 at 0; the member zeroed.</summary>
    private static void ReleaseAndClear<T>(ref T? member) where T : EnbRefCountClass
    {
        member?.ReleaseRef();
        member = null;
    }

    /// <summary>[LAND] XDETAIL_SCALE (1.0), a local of 004691D0 kept for the patches.</summary>
    public float XDetailScale;
    /// <summary>[LAND] YDETAIL_SCALE (1.0), a local of 004691D0 kept for the patches.</summary>
    public float YDetailScale;
    /// <summary>[LAND] COLOR_MAP (100 bytes), a local of 004691D0.</summary>
    public string ColorMapName = "";
    /// <summary>[LAND] DETAIL_MAP (100 bytes), a local of 004691D0.</summary>
    public string DetailMapName = "";
    /// <summary>[LAND] FLIP_TGA (false), a local of 004691D0.</summary>
    public bool FlipTga;

    /// <summary>00468E90: the base 00941880, the fields above at their constructor values, the vtables.</summary>
    public EnbLandClass() { }

    /// <summary>vt+8 = 0046C640 (thunk 004018B6): returns null.</summary>
    public override EnbRenderObjClass Clone() => null!;

    /// <summary>vt+0xC = 0046C660 (thunk 004071FD): 0x23.</summary>
    public override int GetClassId() => 0x23;

    /// <summary>vt+0xD0 Cast_Ray = 0046C680: the field +0x90's 004647C0 (<see cref="EnbLandHeightField.CastRay"/>); no
    /// collision-type test, and the collided object is not written.</summary>
    public override bool CastRay(ref EnbRayCollisionTest test) => HeightField!.CastRay(ref test);

    /// <summary>vt+0xD4 Cast_AABox = 0046C6B0: the field +0x90's 00465030 (<see cref="EnbLandHeightField.CastAABox"/>), the same
    /// way.</summary>
    public override bool CastAABox(ref EnbAABoxCollisionTest test) => HeightField!.CastAABox(ref test);

    /// <summary>vt+0xD8 Cast_OBBox = 0046C6E0: the height field (+0x90) through 00405682 -> 004654E0(test) (<see
    /// cref="EnbLandHeightField.CastOBBox"/>); no collision-type or StartBad test.</summary>
    public override bool CastOBBox(ref EnbOBBoxCollisionTest test)
        => HeightField!.CastOBBox(ref test);

    /// <summary>0046A3A0(iniName, flag) (cdecl): AllocateMemory(0x1228) and the constructor 00468E90; 004691D0(iniName,
    /// flag) (thunk 0040D5D5). True: +0x135 = flag and the land returned. False: the land released (+4 count - 1, vt+0 at
    /// zero), then XOR EAX,EAX and MOV byte ptr [EAX + 0x135],BL write the flag through null, so retail faults there and
    /// never returns null; the port writes through the null local the same way.</summary>
    public static EnbLandClass Create(EnbDX8Wrapper dx8, IEnbFileFactory files, string iniName, byte flag)
    {
        EnbLandClass? land = new EnbLandClass();
        if (!land.Setup(dx8, files, iniName, flag != 0))
        {
            land.ReleaseRef();
            land = null; // XOR EAX,EAX
        }
        land!.Field135 = flag != 0;
        return land;
    }

    /// <summary>The CRT sprintf of "land%04d.ini" (00B766C0) / "land%04d.dcb" (00B76654) with the sector (00A266DA): at
    /// least four digits, zero padded after the sign.</summary>
    public static string FormatName(int sector, string extension)
    {
        string digits = sector < 0 ? (-(long)sector).ToString("D3", System.Globalization.CultureInfo.InvariantCulture)
            : sector.ToString("D4", System.Globalization.CultureInfo.InvariantCulture);
        return "land" + (sector < 0 ? "-" : "") + digits + extension;
    }

    /// <summary>004691D0(iniName, flag) (thiscall): Set_Force_Visible (vt+0x194, 004631A0) with 1; the ini
    /// (IniDocumentLoadFile 009C82E0); +0x90 = 004634F0(iniName, *(DAT_00C006A0 + 0x60) = MaxTextureWidth), none gives
    /// false; [GENERAL] HASSEA into +0xE8 (009CB860, false); [LAND] COLOR_MAP / DETAIL_MAP (IniGetString, "", 100),
    /// XDETAIL_SCALE / YDETAIL_SCALE (009CA770, 1.0), FLIP_TGA (false), Patch_Grid_Width into +0xFC (009CA1C0, 16),
    /// LIGHTMAP_CHUNK into +0x13C (8); +0x108 = +0xFC - 1, +0xF8 = 008C8F60(+0xFC), +0x100 = +0xFC &gt;&gt; 1, +0x104 =
    /// +0xFC^2, +0xEC = field +0x1C - +0xF8, +0xF0 = 1 &lt;&lt; +0xEC, +0xF4 = +0xF0 + 1; the blocks +0xE4 (size * 8 - 4),
    /// +0x1E4 (count), +0x1E8 / +0x1EC (count * 2), +0x1F0 / +0x1F4 / +0x1F8 (count), +0x120C (count * 4), the +0x104 patch
    /// slots +0x18C, the +0x104 patch pointers +0x130 cleared; the display depth (GetDisplayModeInfo) below 17 into +0x134,
    /// the texture format 7 (16-bit) or 2; +0x120 and +0x118 / +0x11C (0094B240); the COLOR_MAP TGA (009D28E0, Open
    /// 009D2980(name, 0), FLIP_TGA clear toggles the descriptor's 0x20, Load 009D2EA0(name, 1, 0); either failing closes it
    /// (009D2920) and gives false) into +0x1210 / +0x1214 (ReadColorMap); DETAIL_MAP into +0x124 (00949550 when not loaded,
    /// +0x5C = +0x58 = 2, 0094CA20(2)); the vertex material +0x128; the +0x12C bits.</summary>
    public bool Setup(EnbDX8Wrapper dx8, IEnbFileFactory files, string iniName, bool flag)
    {
        var tga = new EnbTargaImage(files);
        try { return Setup(dx8, files, iniName, flag, tga); }
        finally { tga.Close(); } // also when a damaged picture ends it
    }

    private bool Setup(EnbDX8Wrapper dx8, IEnbFileFactory files, string iniName, bool flag, EnbTargaImage tga)
    {
        SetForceVisible(true);
        var ini = EnbRenderStateListStore.ReadIni(files, iniName) ?? EnbRetailIniDocument.Parse("");
        HeightField = EnbLandHeightField.Load(files, iniName, dx8.Caps!.DeviceCaps.MaxTextureWidth);
        if (HeightField is null) return false;
        HasSea = EnbRetailIni.GetBool(ini, "GENERAL", "HASSEA", false);
        ColorMapName = EnbRetailIni.GetString(ini, "LAND", "COLOR_MAP", "", 100);
        DetailMapName = EnbRetailIni.GetString(ini, "LAND", "DETAIL_MAP", "", 100);
        XDetailScale = EnbRetailIni.GetFloat(ini, "LAND", "XDETAIL_SCALE", 1f);
        YDetailScale = EnbRetailIni.GetFloat(ini, "LAND", "YDETAIL_SCALE", 1f);
        FlipTga = EnbRetailIni.GetBool(ini, "LAND", "FLIP_TGA", false);
        PatchGridWidth = (uint)EnbRetailIni.GetInt(ini, "LAND", "Patch_Grid_Width", 0x10);
        LightmapChunk = EnbRetailIni.GetInt(ini, "LAND", "LIGHTMAP_CHUNK", 8);
        PatchGridMask = PatchGridWidth - 1;
        PatchGridShift = EnbLandHeightField.Log2(PatchGridWidth);
        PatchGridHalf = PatchGridWidth >> 1;
        PatchCount = PatchGridWidth * PatchGridWidth;
        PatchShift = HeightField.Shift - PatchGridShift;
        PatchSpan = 1 << (PatchShift & 0x1F);
        PatchVertsPerSide = PatchSpan + 1;
        int count = HeightField.Count;
        FieldE4 = new float[(int)HeightField.Size * 2 - 1];
        Field1E4 = new byte[count];
        Field1E8 = new byte[count * 2];
        Field1EC = new byte[count * 2];
        Field1F0 = new byte[count];
        Field1F4 = new byte[count];
        Field1F8 = new byte[count];
        Field120C = new byte[count * 4];
        PatchSlots = new EnbLandPatchSlot[PatchCount];
        for (int i = 0; i < PatchSlots.Length; i++) PatchSlots[i] = new EnbLandPatchSlot();
        Patches = new EnbLandPatch?[PatchCount];
        SixteenBitDisplay = dx8.DisplayBitDepth < 0x11;
        int textureFormat = SixteenBitDisplay ? 7 : 2;
        int side = (int)HeightField.Size;
        Texture120 = EnbTextureClass.CreateBlank(dx8, side, side, textureFormat, 1, 2, false);
        for (int i = 0; i < 2; i++)
        {
            var texture = EnbTextureClass.CreateBlank(dx8, side, side, textureFormat, 1, 0, false);
            Textures118[i] = texture;
            texture.MagFilter = 2;
            texture.MinFilter = 2;
            texture.SetMipFilter(0);
        }
        if (tga.Open(ColorMapName, 0) != 0)
        {
            tga.Close();
            return false;
        }
        if (!FlipTga) tga.Descriptor ^= 0x20;
        if (tga.Load(ColorMapName, 1, false) != 0)
        {
            tga.Close();
            return false;
        }
        ReadColorMap(tga, dx8.Caps.DeviceCaps.MaxTextureWidth);
        var detail = EnbW3DAssetManager.Instance!.GetTexture(DetailMapName, 0, 0, true)!; // read through untested, as retail
        DetailTexture = detail;
        if (!detail.Loaded) detail.LoadForeground();
        detail.MagFilter = 2;
        detail.MinFilter = 2;
        detail.SetMipFilter(2);
        var material = new EnbVertexMaterialClass();
        VertexMaterial = material;
        material.Dirty = true;
        material.Lighting = false;
        ApplySetupShaderBits(flag);
        for (uint i = PatchCount; i != 0;)
        {
            i--;
            Patches[i] = new EnbLandPatch(this);
        }
        BuildIndexBuffers(dx8, PatchVertsPerSide);
        uint grid = PatchGridWidth;
        for (uint x = 0; x < grid; x++)
        {
            for (uint y = 0; y < grid; y++)
            {
                Patches[y * grid + x]!.Build(dx8, PatchVertsPerSide, x * (uint)PatchSpan, (int)(y * (uint)PatchSpan), XDetailScale, YDetailScale);
                grid = PatchGridWidth;
            }
            grid = PatchGridWidth;
        }
        // 00469B32..00469D1B (from the asm; the decompile tests FLIP_TGA where the asm tests the PGM's Is_Available).
        var name = LowerAscii(HeightField.HeightMapName);
        int dot = name.IndexOf('.');
        var pgm = files.GetFile(HeightField.HeightMapName);
        if (dot >= 0 && At(name, dot + 1) == 'p' && At(name, dot + 2) == 'g' && At(name, dot + 3) == 'm' && pgm is not null && pgm.IsAvailable(0))
            SetUpLightmap(files, iniName, ini, name, dot, pgm);
        if (HasSea) SetUpSea(ini);
        EnbLandDisplacement.Create(dx8, HeightField, XDetailScale, YDetailScale);
        if (pgm is not null) files.ReturnFile(pgm);
        tga.Close();
        return true;
    }

    private static char At(string s, int i) => i < s.Length ? s[i] : '\0';

    /// <summary>004691D0's lightmap (00469BD2..00469D17, from the asm): the lowered name's "pgm" becomes "pld" (bytes dot + 2
    /// and dot + 3 = 'l', 'd'); that file (009D0720 through PTR_00BC77DC); use = false; when it is available (vt+0x14(0)):
    /// t = its date (vt+0x3C), use = t &gt; the PGM's date (SETA, unsigned); COLOR_MAP's file, when available with a date
    /// &gt;= t, clears use, then the land ini's (arg 1) the same; both returned (009D0770, the ini's first). Then with use
    /// the load 0046EB60(its name, vt+4); without use or when the load fails the compute 0046E670(ini) and the save
    /// 0046ECF0(its name); the file returned. Deviation: a factory that gives no file object for the .pld throws (retail
    /// calls through null).</summary>
    private void SetUpLightmap(IEnbFileFactory files, string iniName, EnbRetailIniDocument ini, string lowered, int dot, IEnbFileClass pgm)
    {
        var chars = lowered.ToCharArray();
        chars[dot + 2] = 'l';
        chars[dot + 3] = 'd';
        string pldName = new(chars);
        var pld = files.GetFile(pldName)!;
        bool use = false;
        if (pld.IsAvailable(0))
        {
            uint t = pld.GetDateTime();
            use = t > pgm.GetDateTime();
            var colour = files.GetFile(ColorMapName);
            if (colour is not null && colour.IsAvailable(0) && colour.GetDateTime() >= t) use = false;
            var landIni = files.GetFile(iniName);
            if (landIni is not null && landIni.IsAvailable(0) && landIni.GetDateTime() >= t) use = false;
            if (landIni is not null) files.ReturnFile(landIni);
            if (colour is not null) files.ReturnFile(colour);
        }
        _failedLight = null; // other tables may do
        if (!use || !LoadLightmap(pld.FileName()))
        {
            ComputeLightmap(ini);
            SaveLightmap(pld.FileName());
        }
        files.ReturnFile(pld);
    }

    /// <summary>0046EB60(path): fopen(path, "rb") (00B719F0); none gives false. fread (00A279CA) of the count dword must
    /// give 1 item equal to the height field's +0x24; then +0x1E4 (count bytes), +0x1E8 / +0x1EC (count items of 2),
    /// +0x1F0 / +0x1F4 / +0x1F8 (count bytes) each read whole, then +0x1FC (0x100 items of 12): all read gives true, the
    /// first short read false (the blocks read so far stay written); the file closed either way.</summary>
    public bool LoadLightmap(string path)
    {
        FileStream file;
        try { file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read); }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
        using (file)
        {
            int count = HeightField!.Count;
            Span<byte> word = stackalloc byte[4];
            if (Fread(file, word, 4) != 1 || BitConverter.ToInt32(word) != count) return false;
            if (Fread(file, Field1E4!, 1) != count) return false;
            if (Fread(file, Field1E8!, 2) != count) return false;
            if (Fread(file, Field1EC!, 2) != count) return false;
            if (Fread(file, Field1F0!, 1) != count) return false;
            if (Fread(file, Field1F4!, 1) != count) return false;
            if (Fread(file, Field1F8!, 1) != count) return false;
            var table = new byte[0xC00];
            int items = Fread(file, table, 12);
            Buffer.BlockCopy(table, 0, Field1FC, 0, items * 12);
            return items == 0x100;
        }
    }

    /// <summary>0046ECF0(path): fopen(path, "wb") (00B719F4); the count dword (+0x24 of the height field), then the same
    /// blocks as the load, fwrite (00A27B25) stopping at the first short write; fclose. Not in retail, which passes a failed open's
    /// null to fclose: the file is written beside its place and put there whole, for six clients come to one planet at once, and
    /// one that cannot be written is worked out again the next time.</summary>
    public void SaveLightmap(string path)
    {
        string unfinished = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            using (var file = new FileStream(unfinished, FileMode.CreateNew, FileAccess.Write, FileShare.None)) WriteLightmap(file);
            File.Move(unfinished, path, true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            try { File.Delete(unfinished); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
    }

    private void WriteLightmap(FileStream file)
    {
        int count = HeightField!.Count;
        file.Write(BitConverter.GetBytes(count));
        file.Write(Field1E4.AsSpan(0, count));
        file.Write(Field1E8.AsSpan(0, count * 2));
        file.Write(Field1EC.AsSpan(0, count * 2));
        file.Write(Field1F0.AsSpan(0, count));
        file.Write(Field1F4.AsSpan(0, count));
        file.Write(Field1F8.AsSpan(0, count));
        var table = new byte[0xC00];
        Buffer.BlockCopy(Field1FC, 0, table, 0, 0xC00);
        file.Write(table);
    }

    // fread(buffer, size, n = buffer.Length / size): the whole items read.
    private static int Fread(Stream file, Span<byte> buffer, int size)
    {
        int total = 0;
        while (total < buffer.Length)
        {
            int n = file.Read(buffer[total..]);
            if (n == 0) break;
            total += n;
        }
        return total / size;
    }

    /// <summary>0046E670(ini) (thiscall, from its asm): for n = 0, 1, .. while the ini has the section "SHADOW%d"
    /// (00A266DA, 009C8DD0): Asset (IniGetString, "", 0x80) through Create_Render_Obj (asset manager vt+0x14); a made
    /// object (held raw, 00474080: no AddRef) takes Scale (009CA770, 1.0) through vt+0x164, the 3x4 matrix M
    /// (IniGetString, "", 0x100; strtok "," (00A27187), atof (00A278F6) stored as float, column by column (three rows
    /// each) into the identity; the first null token leaves the rest) through vt+0x50, and joins the caster vector
    /// (004740E0(end, 1, &amp;obj)); the held reference is released either way. Then a copy of the heights (count * 2
    /// bytes) and a zeroed mark block (count bytes); 0046E120(casters, marks); 0046EF60; then 0046F120, 00473290 and
    /// 00470F80 (EnbLandLightmapCompute.cs), the marked entries' +0x1E8 / +0x1EC = 0xFFFF, the heights restored from
    /// the copy, and the casters released (004740B0 each) with the vector.</summary>
    public void ComputeLightmap(EnbRetailIniDocument ini)
    {
        var casters = new EnbRenderObjRefVector();
        for (int n = 0; ini.TryGetSection("SHADOW" + n.ToString(System.Globalization.CultureInfo.InvariantCulture), out _); n++)
        {
            string section = "SHADOW" + n.ToString(System.Globalization.CultureInfo.InvariantCulture);
            string asset = EnbRetailIni.GetString(ini, section, "Asset", "", 0x80);
            var assets = EnbW3DAssetManager.Instance!;
            var obj = assets.CreateRenderObj(asset);
            if (obj is null) continue;
            obj.Scale(EnbRetailIni.GetFloat(ini, section, "Scale", 1f));
            var m = ParseShadowMatrix(EnbRetailIni.GetString(ini, section, "M", "", 0x100));
            obj.SetTransform(m);
            casters.Insert(casters.Count, 1, obj);
            obj.ReleaseRef();
        }
        var field = HeightField!;
        int count = field.Count;
        var savedHeights = field.Heights.AsSpan(0, count).ToArray();
        var marks = new byte[count];
        CastShadows(casters, marks);
        BuildShadeTables();
        ComputeNormalIndices();
        ComputeHorizons(out var up, out var down, out var sides);
        ShadeVertices(up, down, sides);
        for (int i = 0; i < field.Count; i++)
        {
            if (marks[i] == 0) continue;
            Field1E8![i * 2] = Field1E8[i * 2 + 1] = 0xFF;
            Field1EC![i * 2] = Field1EC[i * 2 + 1] = 0xFF;
        }
        savedHeights.CopyTo(field.Heights, 0);
        casters.Clear();
    }

    /// <summary>0046E670's M: the identity 3x4, then strtok "," (00A27187) tokens through atof (00A278F6, the double
    /// stored as float) column by column, rows 0..2 of each; the first null token leaves the rest as they are.</summary>
    public static EnbMatrix3D ParseShadowMatrix(string text)
    {
        Span<float> m = stackalloc float[12];
        m[0] = 1f; m[5] = 1f; m[10] = 1f;
        var tokens = text.Split(',', StringSplitOptions.RemoveEmptyEntries);
        int next = 0;
        for (int column = 0; column < 4; column++)
            for (int row = 0; row < 3; row++)
            {
                if (next >= tokens.Length) continue;
                m[row * 4 + column] = EnbDazzleTables.Atof(tokens[next++]);
            }
        return new EnbMatrix3D
        {
            M11 = m[0], M12 = m[1], M13 = m[2], M14 = m[3],
            M21 = m[4], M22 = m[5], M23 = m[6], M24 = m[7],
            M31 = m[8], M32 = m[9], M33 = m[10], M34 = m[11],
        };
    }

    /// <summary>0046E120(casters, marks) (thiscall, from its asm): nothing with WRAPPING (field +0x18). Per caster: its
    /// box (vt+0xF4); top = 0.0f, replaced by the box's low z (c.z - e.z) unless 0.0 &gt; it; the low corner (c.x - e.x,
    /// c.y - e.y) to the grid (00463E00); the high corner (c + e per axis); top = the high z unless top &gt; it; the high
    /// corner to the grid. A high u or v below the low one (or unordered) skips the caster. x0 = __ftol(floor(u0))
    /// (00A26D75), x1 = __ftol(ceil(u1)) (00A27827), y0 / y1 alike; x0 / y0 below 0 -&gt; 0, x1 / y1 at least size -&gt;
    /// size - 1. For y = y0..y1, x = x0..x1: the sample p (00463E70); when p.z &lt; top (or unordered): d = (0, 0, p.z -
    /// top), |d|^2 = (dz*dz + dy*dy) + dx*dx, the direction d times 00447C40(|d|^2) unless |d|^2 is 0.0f (TEST AH,0x40),
    /// the length FSQRT(|d|^2); a RayCollisionTestClass (result: StartBad 0, Fraction 1.0, Normal 0, SurfaceType 0,
    /// ComputeContactPoint 1, ContactPoint 0; type 1; no collided object; P0 (p.x, p.y, top), P1 p, byte +0x40 0)
    /// through the caster's vt+0xD0; Fraction &lt; 1.0 (or unordered): the height (00463D90) = the contact z when above
    /// p.z, else p.z, and marks[y * size + x] = 1.</summary>
    public void CastShadows(EnbRenderObjRefVector casters, byte[] marks)
    {
        var field = HeightField!;
        if (field.Wrapping) return;
        int size = (int)field.Size;
        for (int k = 0; k < casters.Count; k++)
        {
            var caster = casters[k]!;
            var box = caster.GetBoundingBox();
            float top = 0f;
            float lowZ = box.Center.Z - box.Extent.Z;
            float lowY = box.Center.Y - box.Extent.Y;
            float lowX = box.Center.X - box.Extent.X;
            if (!(0f > lowZ)) top = lowZ;
            field.WorldToGrid(lowX, lowY, out float u0, out float v0);
            float highX = box.Center.X + box.Extent.X;
            float highY = box.Extent.Y + box.Center.Y;
            float highZ = box.Extent.Z + box.Center.Z;
            if (!(top > highZ)) top = highZ;
            field.WorldToGrid(highX, highY, out float u1, out float v1);
            if (!(u1 >= u0)) continue;
            if (!(v1 >= v0)) continue;
            int x0 = (int)EnbX87.Ftol(EnbX87.CrtFloor(u0));
            int x1 = (int)EnbX87.Ftol(EnbX87.CrtCeil(u1));
            int y0 = (int)EnbX87.Ftol(EnbX87.CrtFloor(v0));
            int y1 = (int)EnbX87.Ftol(EnbX87.CrtCeil(v1));
            if (x0 < 0) x0 = 0;
            if (x1 >= size) x1 = size - 1;
            if (y0 < 0) y0 = 0;
            if (y1 >= size) y1 = size - 1;
            for (int y = y0; y <= y1; y++)
            {
                int row = y * size;
                for (int x = x0; x <= x1; x++)
                {
                    var p = field.SamplePoint((uint)x, (uint)y);
                    if (p.Z >= top) continue;
                    float dz = p.Z - top;
                    float dy = 0f, dx = 0f;
                    float length2 = dz * dz + dy * dy;
                    length2 = length2 + dx * dx;
                    var direction = new System.Numerics.Vector3(dx, dy, dz);
                    if (!(length2 == 0f || float.IsNaN(length2)))
                    {
                        double f = EnbCollisionMath.InvSqrt(length2);
                        direction = new System.Numerics.Vector3((float)(f * dx), (float)(dy * f), (float)(dz * f));
                    }
                    float length = (float)Math.Sqrt(length2);
                    var test = new EnbRayCollisionTest
                    {
                        Result = new EnbCastResultStruct { StartBad = false, Fraction = 1f, ComputeContactPoint = true },
                        CollisionType = 1,
                        CollidedRenderObj = null,
                        Ray = new EnbLineSegClass
                        {
                            P0 = new System.Numerics.Vector3(p.X, p.Y, top), P1 = p,
                            Delta = new System.Numerics.Vector3(dx, dy, dz), Direction = direction, Length = length,
                        },
                        Byte40 = 0,
                    };
                    caster.CastRay(ref test);
                    if (test.Result.Fraction >= 1f) continue;
                    float height = test.Result.ContactPoint.Z > p.Z ? test.Result.ContactPoint.Z : p.Z;
                    field.SetHeight(height, (uint)x, (uint)y);
                    marks[row + x] = 1;
                }
            }
        }
    }

    /// <summary>DAT_00BDC0E8..00BDCCF0 + 7 * 0xC00: eight tables of 0x100 entries of three floats that 0046EF60 fills.</summary>
    public static readonly float[] ShadeTables = new float[8 * 0x300];

    // 00AE97BC / 00AE97DC: the eight pairs 0046EF60 scales by.
    private static readonly uint[] ShadeScaleA = [0x3F3504F3, 0x3E95F61A, 0xBE95F61A, 0xBF3504F3, 0xBF3504F3, 0xBE95F61A, 0x3E95F61A, 0x3F3504F3];
    private static readonly uint[] ShadeScaleB = [0x3E95F61A, 0x3F3504F3, 0x3F3504F3, 0x3E95F61A, 0xBE95F61A, 0xBF3504F3, 0xBF3504F3, 0xBE95F61A];

    /// <summary>0046EF60 (from its asm, x87 at 24-bit precision): +0xE4[i] = 1.0f / (i + 1) (FILD qword, FDIVR) for i &lt;
    /// size * 2 - 1 (unsigned); then for i = 0..0xFF: x = the float of bits ((i + 0x770) &lt;&lt; 19) | 0x7FFFF,
    /// a = 1.5707964f (00AE9814) - atan(x / 1) (FPATAN, FSUBP), s = (float)sin(a) (FSTP), f = (a - sin(a + a) * 0.5
    /// (00AE8728, double)) * 0.15915494f (00AE9818), g = s * s * 0.125f (00AE9AB8); table k (k = 0..7) entry i =
    /// f * 00AE97BC[k], f * 00AE97DC[k], g. FPATAN / FSIN give extended results: the port takes Math.Atan / Math.Sin in double
    /// and rounds where retail's FSUB / FMUL round to 24 bits.</summary>
    public void BuildShadeTables()
    {
        var e4 = FieldE4!;
        uint n = HeightField!.Size * 2 - 1;
        for (uint i = 0; i < n; i++) e4[i] = 1f / (float)(i + 1);
        float halfPi = BitConverter.Int32BitsToSingle(0x3FC90FDB);
        float inverseTwoPi = BitConverter.Int32BitsToSingle(0x3E22F983);
        for (int i = 0; i < 0x100; i++)
        {
            float x = BitConverter.Int32BitsToSingle((int)((uint)((i & 0xFF) + 0x770) << 19 | 0x7FFFF));
            float a = (float)(halfPi - Math.Atan(x));
            float s = (float)Math.Sin(a);
            float twoA = a + a;
            float half = (float)(Math.Sin(twoA) * 0.5);
            float f = (float)((double)(float)((double)a - half) * inverseTwoPi);
            float g = (float)((double)(float)((double)s * s) * 0.125f);
            for (int k = 0; k < 8; k++)
            {
                int at = k * 0x300 + i * 3;
                ShadeTables[at] = (float)((double)f * BitConverter.Int32BitsToSingle((int)ShadeScaleA[k]));
                ShadeTables[at + 1] = (float)((double)f * BitConverter.Int32BitsToSingle((int)ShadeScaleB[k]));
                ShadeTables[at + 2] = g;
            }
        }
    }

    // _strlwr 00A27F25 in the C locale: A..Z to a..z, every other byte kept.
    private static string LowerAscii(string s)
    {
        var chars = s.ToCharArray();
        for (int i = 0; i < chars.Length; i++) if (chars[i] is >= 'A' and <= 'Z') chars[i] = (char)(chars[i] + 0x20);
        return new string(chars);
    }

    /// <summary>004691D0's sea swatch (00469D1B..00469F2E): [SEA] SWATCH (IniGetString, "water_swatch", 100), SEA_LEVEL into +0x160 (0.0), DETAIL_SCALE / 2 / 3 / 4 into +0x164..+0x170
    /// (1.0); the render object from the asset manager (vt+0x14 Create_Render_Obj); with one, Class_ID (vt+0xC) 0: the model 0093EDB0 (referenced; retail never releases it, here it is
    /// released when it has been read), its material description +0x7C: +0x174 = the pass count capped at 2, per pass 009466A0(pass, 0 / 1) into +0x140 / +0x144 + 8 * pass (referenced),
    /// the pass shader (+0x94) into +0x150 + 4 * pass and the pass vertex material (+0xA4, referenced) into +0x158 + 4 * pass; the render object released. Then +0x150 and +0x154 each
    /// lose 0x200 and 0x80000 and gain 0x100.</summary>
    private void SetUpSea(EnbRetailIniDocument ini)
    {
        string swatch = EnbRetailIni.GetString(ini, "SEA", "SWATCH", "water_swatch", 100);
        SeaLevel = EnbRetailIni.GetFloat(ini, "SEA", "SEA_LEVEL", 0f);
        SeaDetailScales[0] = EnbRetailIni.GetFloat(ini, "SEA", "DETAIL_SCALE", 1f);
        SeaDetailScales[1] = EnbRetailIni.GetFloat(ini, "SEA", "DETAIL_SCALE2", 1f);
        SeaDetailScales[2] = EnbRetailIni.GetFloat(ini, "SEA", "DETAIL_SCALE3", 1f);
        SeaDetailScales[3] = EnbRetailIni.GetFloat(ini, "SEA", "DETAIL_SCALE4", 1f);
        var assets = EnbW3DAssetManager.Instance!;
        if (assets.CreateRenderObj(swatch) is { } obj)
        {
            if (obj.GetClassId() == 0)
            {
                var model = EnbRenderObjectInstanceLocal.GetModel((EnbMeshClass)obj)!; // +0x7C read through untested
                var desc = model.CurrentMaterial;
                SeaPassCount = desc.PassCount;
                if (SeaPassCount > 2) SeaPassCount = 2;
                for (int pass = 0; pass < SeaPassCount; pass++)
                {
                    SeaTextures[pass * 2] = GetPassTexture(desc, pass, 0);
                    SeaTextures[pass * 2 + 1] = GetPassTexture(desc, pass, 1);
                    Shaders150[pass] = desc.Shaders[pass];
                    var material = desc.VertexMaterials[pass];
                    material?.AddRef();
                    SeaVertexMaterials[pass] = material;
                }
                model.ReleaseRef();
            }
            obj.ReleaseRef();
        }
        Shaders150[0] = (Shaders150[0] & 0xFFFFFDFF | 0x100) & 0xFFF7FFFF;
        Shaders150[1] = (Shaders150[1] & 0xFFF7FDFF) | 0x100;
    }

    // 009466A0(pass, stage): the whole-pass texture at +0x74 + (pass * 2 + stage) * 4, referenced.
    private static EnbTextureClass? GetPassTexture(EnbMaterialDescription desc, int pass, int stage)
    {
        var texture = desc.Textures[pass * 2 + stage];
        texture?.AddRef();
        return texture;
    }

    /// <summary>00478240(n) (from its asm): for level 4 down to 0, s = 1 &lt;&lt; level, q = (n - 1) / s (signed): the strip
    /// count (q + 2) * q * 2 - 2 into +0xA8 + 4 * level and an index buffer of count + 2 (009512C0(count + 2, 0)) into
    /// +0x94 + 4 * level, written whole (00951160 / 009511D0): for r = s, 2s, .. below n, alternately (first) per c = 0, s,
    /// .. below n - s the pair (r * n + c, c + (r - s) * n), then (r + 1) * n - 1, (r - s + 1) * n - 1, and (r + 1) * n - 1
    /// twice; and (second) (r - s + 1) * n - 1, (r + 1) * n - 1, then per c = n - 1, n - 1 - s, .. above 0 the pair ((r - s)
    /// * n - s + c, c + r * n - s), then the last second value twice (0 when n - 1 &lt;= 0). Levels 1..4 also: the edge count
    /// q * 12 into +0xD0 + 4 * level and its buffer (009512C0(q * 12, 0)) into +0xBC + 4 * level, with h = s &gt;&gt; 1:
    /// per c = s .. n (inclusive) (c - s) * n, c * n, (c - h) * n; per c = s .. below n (c - s + 1) * n - 1, (c - h + 1) *
    /// n - 1, (c + 1) * n - 1; per c: c - s, c - h, c; per c with b = (n - 1) * n: b - s + c, c + b, c + b - h. The
    /// indices are 16-bit (the asm stores the low words).</summary>
    private void BuildIndexBuffers(EnbDX8Wrapper dx8, int n)
    {
        for (int level = 4; ; level--)
        {
            int s = 1 << level;
            int q = (n - 1) / s;
            int count = (q + 2) * q * 2 - 2;
            StripIndexCounts[level] = count;
            var strip = EnbIndexBufferClass.CreateDevice(dx8, (ushort)(count + 2), 0);
            StripIndexBuffers[level] = strip;
            var w = strip.Lock(0, strip.IndexCount);
            int p = 0;
            bool first = true;
            for (int r = s; r < n; r += s)
            {
                if (first)
                {
                    for (int c = 0; c < n - s; c += s)
                    {
                        w[p++] = (ushort)(r * n + c);
                        w[p++] = (ushort)(c + (r - s) * n);
                    }
                    ushort last = (ushort)((r + 1) * n - 1);
                    w[p++] = last;
                    w[p++] = (ushort)((r - s + 1) * n - 1);
                    w[p++] = last;
                    w[p++] = last;
                }
                else
                {
                    w[p++] = (ushort)((r - s + 1) * n - 1);
                    w[p++] = (ushort)((r + 1) * n - 1);
                    int value = 0;
                    for (int c = n - 1; c > 0; c -= s)
                    {
                        w[p++] = (ushort)((r - s) * n - s + c);
                        value = c + (r * n - s);
                        w[p++] = (ushort)value;
                    }
                    w[p++] = (ushort)value;
                    w[p++] = (ushort)value;
                }
                first = !first;
            }
            strip.Unlock();
            if (level != 0)
            {
                int edgeCount = q * 12;
                EdgeIndexCounts[level] = edgeCount;
                var edge = EnbIndexBufferClass.CreateDevice(dx8, (ushort)edgeCount, 0);
                EdgeIndexBuffers[level] = edge;
                var e = edge.Lock(0, edge.IndexCount);
                int h = s >> 1;
                p = 0;
                for (int c = s; c <= n; c += s)
                {
                    e[p++] = (ushort)((c - s) * n);
                    e[p++] = (ushort)(c * n);
                    e[p++] = (ushort)((c - h) * n);
                }
                for (int c = s; c < n; c += s)
                {
                    e[p++] = (ushort)((c - s + 1) * n - 1);
                    e[p++] = (ushort)((c - h + 1) * n - 1);
                    e[p++] = (ushort)((c + 1) * n - 1);
                }
                for (int c = s; c < n; c += s)
                {
                    e[p++] = (ushort)(c - s);
                    e[p++] = (ushort)(c - h);
                    e[p++] = (ushort)c;
                }
                int b = (n - 1) * n;
                for (int c = s; c < n; c += s)
                {
                    e[p++] = (ushort)(b - s + c);
                    e[p++] = (ushort)(c + b);
                    e[p++] = (ushort)(c + (b - h));
                }
                edge.Unlock();
            }
            if (level == 0) break;
        }
    }

    /// <summary>004691D0's colour map (from its asm, 00469689..00469972): +0x1210 = height * width * 3 bytes; 24 bits per
    /// pixel: the pixels copied whole (REP MOVSD / MOVSB); 32: +0x1214 = width * height bytes and per row, per column (i =
    /// width * row + column) bytes 0..2 into +0x1210 [i * 3] and byte 3 into +0x1214 [i]. When maxSize &lt; width
    /// (unsigned): a maxSize^2 box downsample with f = width / maxSize (unsigned): per output row and column the f rows
    /// by f columns from (row * f, column * f) summed (uint) per byte, each sum / (f * f) stored as a byte; +0x1214 only
    /// when it exists; both replace the originals.</summary>
    private void ReadColorMap(EnbTargaImage tga, uint maxSize)
    {
        int width = tga.Width, height = tga.Height;
        int size = height * width * 3;
        var rgb = new byte[size];
        ColorMapRgb = rgb;
        var pixels = tga.Pixels.Span;
        if (tga.BitsPerPixel == 0x18)
        {
            pixels[..size].CopyTo(rgb);
        }
        else if (tga.BitsPerPixel == 0x20)
        {
            var alpha = new byte[height * width];
            ColorMapAlpha = alpha;
            for (int row = 0; row < height; row++)
            {
                for (int column = 0; column < width; column++)
                {
                    int i = width * row + column;
                    rgb[i * 3] = pixels[i * 4];
                    rgb[i * 3 + 1] = pixels[i * 4 + 1];
                    rgb[i * 3 + 2] = pixels[i * 4 + 2];
                    alpha[i] = pixels[i * 4 + 3];
                }
            }
        }
        if (maxSize >= (uint)width) return;
        int count = (int)(maxSize * maxSize);
        var rgbOut = new byte[count * 3];
        byte[]? alphaOut = ColorMapAlpha is not null ? new byte[count] : null;
        uint f = (uint)width / maxSize;
        uint area = f * f;
        int sourceRow = 0, targetRow = 0;
        for (uint rows = maxSize; rows != 0; rows--)
        {
            int sourceColumn = 0;
            for (int column = 0; (uint)column < maxSize; column++)
            {
                uint s0 = 0, s1 = 0, s2 = 0, sa = 0;
                for (uint r = 0; r < f; r++)
                {
                    int i = (sourceRow + (int)r) * width + sourceColumn;
                    for (uint c = f; c != 0; c--, i++)
                    {
                        s0 += rgb[i * 3];
                        s1 += rgb[i * 3 + 1];
                        s2 += rgb[i * 3 + 2];
                        if (ColorMapAlpha is not null) sa += ColorMapAlpha[i];
                    }
                }
                int o = targetRow + column;
                rgbOut[o * 3] = (byte)(s0 / area);
                rgbOut[o * 3 + 1] = (byte)(s1 / area);
                rgbOut[o * 3 + 2] = (byte)(s2 / area);
                if (alphaOut is not null) alphaOut[o] = (byte)(sa / area);
                sourceColumn += (int)f;
            }
            sourceRow += (int)f;
            targetRow += (int)maxSize;
        }
        ColorMapRgb = rgbOut;
        if (ColorMapAlpha is not null) ColorMapAlpha = alphaOut;
    }

    /// <summary>The +0x12C writes of 004691D0 after the vertex material 0092E8D0 (+0x128): clear 0x1C00, clear 0x3C00, set
    /// 0x10000, bits 20..23 = 0xB with the flag else 2, clear 0x200, set 0x100, set 0x80000; only the last value
    /// stays.</summary>
    public void ApplySetupShaderBits(bool flag)
    {
        uint old = Shader;
        uint select = (flag ? 0xBu : 2u) * 0x100000;
        uint value = select | (old & 0xFF0FC1FF) | 0x10000;
        Shader = value | 0x80100;
    }
}

/// <summary>A 0x28-byte patch slot of LandClass +0x18C (constructor 00474990, destructor 004749D0).</summary>
public sealed class EnbLandPatchSlot
{
    /// <summary>+0x00..+0x0C: four reference-counted objects (004749D0 releases each); 0047A2F0 stores the ".d" vertex
    /// buffer (+0), its index buffer (+4), the ".s" vertex buffer (+8) and its index buffer (+0xC).</summary>
    public readonly object?[] Refs = new object?[4];
    /// <summary>+0x10..+0x1C: 0047A2F0: the ".d" vertex and index counts, then the ".s" ones.</summary>
    public readonly uint[] Field10 = new uint[4];
    /// <summary>+0x20.</summary>
    public bool Field20;
    /// <summary>+0x24.</summary>
    public uint Field24;
}

/// <summary>A land patch (0x30 bytes, made by 00474530(land)).</summary>
public sealed class EnbLandPatch
{
    /// <summary>+0x00: the vertex buffer (FVF 0x202: position, two texture coordinates).</summary>
    public EnbVertexBufferClass? Vertices;
    /// <summary>+0x04: the land.</summary>
    public EnbLandClass Land;
    /// <summary>+0x08: +0x0C squared.</summary>
    public int VertexCount;
    /// <summary>+0x0C: the vertices a side.</summary>
    public int Side;
    /// <summary>+0x10: the level 0046B3C0 gives it (0..4) and 0046AA40 lowers (0 at construction).</summary>
    public int Level;
    /// <summary>+0x14: 0046B3C0's edge bits (1 left, 2 right, 4 above, 8 below: that neighbour's level is lower).</summary>
    public uint EdgeFlags;
    /// <summary>+0x18: the patch's world x, 0046B3C0's cell x times the patch size.</summary>
    public float X;
    /// <summary>+0x1C: the patch's world y.</summary>
    public float Y;
    /// <summary>+0x20: 0 (0046B3C0 writes 0).</summary>
    public float Z;
    /// <summary>+0x24: 0046B3C0: the patch box is not outside the camera's frustum.</summary>
    public bool Visible;
    /// <summary>+0x28: (highest + lowest vertex z) * 0.5 (00AE7930).</summary>
    public float MidHeight;
    /// <summary>+0x2C: 0046AA40's visited byte (0046B3C0 clears it).</summary>
    public bool Visited;

    /// <summary>004745D0: n = the land's edge index count of the patch's level / 4; per edge bit 1, 2, 4, 8 the triangle
    /// list of n / 3 triangles from n times the bit's place, over the patch's vertices (as a word).</summary>
    public void DrawEdges(EnbDX8Wrapper dx8)
    {
        int n = Land.EdgeIndexCounts[Level] >> 2;
        if ((EdgeFlags & 1) != 0) dx8.DrawTriangleList(0, n / 3, 0, (ushort)VertexCount);
        if ((EdgeFlags & 2) != 0) dx8.DrawTriangleList(n, n / 3, 0, (ushort)VertexCount);
        if ((EdgeFlags & 4) != 0) dx8.DrawTriangleList(n * 2, n / 3, 0, (ushort)VertexCount);
        if ((EdgeFlags & 8) != 0) dx8.DrawTriangleList(n * 3, n / 3, 0, (ushort)VertexCount);
    }

    /// <summary>00474530(land): +0 = 0, +4 = land, +0x10..+0x20 = 0 (the field defaults).</summary>
    public EnbLandPatch(EnbLandClass land) => Land = land;

    /// <summary>004746C0(side, x0, y0, xScale, yScale): +0x0C = side, +0x08 = side^2, +0 = 0094F330(0x202, side^2, 0, 0),
    /// then 00474790.</summary>
    public void Build(EnbDX8Wrapper dx8, int side, uint x0, int y0, float xScale, float yScale)
    {
        Side = side;
        VertexCount = side * side;
        Vertices = EnbVertexBufferClass.CreateStatic(dx8, 0x202, (ushort)VertexCount, 0);
        FillVertices(x0, y0, xScale, yScale);
    }

    /// <summary>00474790(x0, y0, xScale, yScale) (from its asm): inv = 1.0 (00AE7240) / (float)field size (FILD qword,
    /// FDIVR), zInv = 1.0 / field +0x14; the buffer locked whole (0094F030); lowest = 2.0, highest = -1.0; per row r and
    /// column c (r outer): v = (r + y0) * inv, u = (x0 + c) * inv; the vertex (c, r, z, u, v, u * xScale, v * yScale) with z =
    /// 00463CD0(x0 + c, r + y0) * zInv; lowest = z when not (lowest &lt; z) (FCOMP C0, unordered too), highest = z when not
    /// (highest &gt; z) (C0 | C3); unlocked (0094F090); +0x28 = (highest + lowest) * 0.5.</summary>
    private void FillVertices(uint x0, int y0, float xScale, float yScale)
    {
        var field = Land.HeightField!;
        float inv = 1f / (float)(long)field.Size;
        float zInv = 1f / field.ScaleZ;
        var bytes = Vertices!.LockWriteAll();
        var v = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, float>(bytes);
        float lowest = 2f, highest = -1f;
        int o = 0;
        for (int r = 0; r < Side; r++)
        {
            float rowY = (float)r;
            float vv = (float)(r + y0) * inv;
            float vv2 = vv * yScale;
            uint x = x0;
            for (int c = 0; c < Side; c++, x++)
            {
                v[o] = (float)c;
                v[o + 1] = rowY;
                float z = field.ScaledHeightAt(x, (uint)(r + y0)) * zInv;
                if (!(lowest < z)) lowest = z;
                if (!(highest > z)) highest = z;
                v[o + 2] = z;
                v[o + 4] = vv;
                v[o + 6] = vv2;
                float uu = (float)(int)x * inv;
                v[o + 3] = uu;
                v[o + 5] = uu * xScale;
                o += 7;
            }
        }
        Vertices.UnlockWrite();
        MidHeight = (highest + lowest) * 0.5f;
    }
}

/// <summary>The caster vector 0046E670 keeps on its stack (std::vector of reference-counted render object pointers:
/// +0x04 first, +0x08 last, +0x0C end of storage). Insert is 004740E0(position, n, value): every slot it fills with the
/// value takes a reference (00474450 / 00474480); the shifts and the regrowth copy (00474450) and release (004740B0)
/// the moved pointers in pairs, so only the n new references remain.</summary>
public sealed class EnbRenderObjRefVector
{
    private readonly EnbStdVector<EnbRenderObjClass?> items = new();

    /// <summary>(+0x08 - +0x04) / 4, 0 with no storage.</summary>
    public int Count => items.Count;

    public EnbRenderObjClass? this[int index] => items[index];

    /// <summary>004740E0(position, n, value).</summary>
    public void Insert(int position, int count, EnbRenderObjClass? value)
    {
        for (int i = 0; i < count; i++) value?.AddRef();
        items.Insert(position, count, value);
    }

    /// <summary>The vector's destruction in 0046E670's tail: each pointer released (count - 1, vt+0 at zero) and
    /// cleared, then the storage freed.</summary>
    public void Clear()
    {
        foreach (var item in items.AsSpan()) item?.ReleaseRef();
        items.Tidy();
    }
}
