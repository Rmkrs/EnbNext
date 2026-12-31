using System.Numerics;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The galaxy map's system element (galaxy_map_robj.cpp; 0x120; vtables 00B05A44 / 00B05A2C at +8 / 00B05A28 at
/// +0x10), built by 007B2B30 on the walled UI element 00976320: the system's icon (sm_system00.tga in an emissive vertex
/// material) and its name in a GALAXY_MAP_SYSTEM_NAME text element. Slots that differ from the element's 00B12A44: vt+4
/// 007B30D0 (the destructor 007B3100, then the free with bit 0), Render vt+0x24 007B32E0, vt+0x34 007B3260, vt+0x38
/// 007B32B0, vt+0x54 007B31F0.</summary>
public unsafe class EnbGalaxyMapRenderObj : EnbInterfaceElementRenderObj
{
    /// <summary>00B9EB1C / 00B9EB20: the element's polygon and vertex counts, 2 and 4 in client.exe's data.</summary>
    public static int ElementMaxPolygons = 2, ElementMaxVertices = 4;
    /// <summary>00B9EB24: the name scale, -1.0f in client.exe's data until the first build reads galaxy_map_c.ini.</summary>
    public static float SystemNameScale = -1.0f;
    /// <summary>00AE7840: WWMATH_EPSILON (0x38D1B717, 1e-4f).</summary>
    private static readonly float Epsilon = BitConverter.Int32BitsToSingle(0x38D1B717);
    /// <summary>00AFEB70: 0x3B03126F (0.002f).</summary>
    private static readonly float PulseScale = BitConverter.Int32BitsToSingle(0x3B03126F);
    /// <summary>00AFF7EC: 0.75f.</summary>
    private const float PulseDepth = 0.75f;

    /// <summary>+0xF4: flags; bit 0 from the entry's +0xC, bits 1 and 2 set by 007B2B30. The element 00976320 leaves the
    /// byte as the allocation left it; the port starts it at 0.</summary>
    public byte FlagsF4;
    /// <summary>+0xF8: the name text element (a reference held).</summary>
    public EnbInterfaceTextElementRenderObj? NameElement;
    /// <summary>+0xFC: the icon texture (a reference held).</summary>
    public EnbTextureClass? IconTexture;
    /// <summary>+0x100: the icon's vertex material (a reference held).</summary>
    public EnbVertexMaterialClass? IconMaterial;
    /// <summary>+0x104..+0x10C: the system's colour.</summary>
    public Vector3 Colour;
    /// <summary>+0x110 / +0x114: the name's offset from the element's position (Set_Position 007B31F0).</summary>
    public float Offset110, Offset114;
    /// <summary>+0x118: the pulse clock (Render 007B32E0; 0 means no pulse).</summary>
    public uint PulseClock;
    /// <summary>+0x11C: the entry's kind.</summary>
    public int Kind;

    /// <summary>007B2B30(entry) (thiscall, RET 4), in the asm order: the element 00976320(00B9EB1C, 00B9EB20); +0xF4 = ((+0xF4 ^ entry +0xC)
    /// &amp; 1 ^ +0xF4) | 6; +0xF8 / +0xFC / +0x100 = 0; +0x104.. = the entry's colour; +0x110..+0x118 = 0; +0x11C = its kind; the vtables.
    /// 00B9EB24 below 0.0 (FCOMP, TEST AH,1: unordered too): galaxy_map_c.ini (00B90880, IniDocumentCtorFromFile 009C7EB0), [GalaxyMap]
    /// (00B8CF94) SystemNameScale (00B9EBB8) through 009CA770 with 0.3f, stored (FST) into 00B9EB24; below WWMATH_EPSILON (or unordered):
    /// ReportFailIfTriggered("_name_scale &lt; WWMATH_EPSILON" 00B9EB5C, galaxy_map_robj.cpp 00B9EB80, 0x41), which reports and continues, and
    /// 00B9EB24 = 0.3f; the document destroyed (009C7FC0). A new 0x4E8 text element 006D47C0("GALAXY_MAP_SYSTEM_NAME" 00B9EB40, null, null)
    /// through 0051C600 (a plain store) into a temporary: retained, the old +0xF8 released, +0xF8 = it, the temporary released.
    /// SetTextWidgetText 006CDBC0(the entry's name or "" 00AE70A4, 0); its +0x494..+0x49C = +0x104.. +0x4A4..+0x4B0 = +0x494..+0x4A0 (dwords);
    /// 006D8940(00B9EB24); its +0x450 = 1. By the kind (the jump table 007B2F78): 0 -&gt; its style +0x2C (+0x120) = 0, +0x30 (+0x124) = 4; 1
    /// -&gt; 0 and 3; 2 -&gt; 2 and 0; 3 -&gt; 1 and 0; others nothing. The asset manager DAT_00BFAEE0's vt+0x30 Get_Texture("sm_system00.tga"
    /// 00B9EB2C, 1, 0, 1) through 0047D010 (a plain store) into +0xFC as above. A new 0x70 vertex material 0092E8D0 through 0075CFA0 into
    /// +0x100 as above; ambient 0 (0092EDF0), diffuse 0 (0092EE80), specular 0 (0092EF10), emissive +0x104.. (0092EF70); +0x6C = 1, +0x60 = 1;
    /// MarkRenderMaterialInstanceLocal 0092EB20. Last 007B3770(this, &amp;v, &amp;v, 0) (thunk 004089CC) with the one stack pair v = (-0.5f,
    /// -5.0f) (007B2F3C..007B2F59), see <see cref="Place"/>. The ini document is a heap object here, as the other ports of 009C7EB0 make
    /// it.</summary>
    public EnbGalaxyMapRenderObj(EnbGalaxyMapSystem* entry) : base(ElementMaxPolygons, ElementMaxVertices)
    {
        try
        {
            FlagsF4 = (byte)((((FlagsF4 ^ (byte)entry->HashId0C) & 1) ^ FlagsF4) | 6);
            NameElement = null;
            IconTexture = null;
            IconMaterial = null;
            Colour = entry->Colour20;
            Offset110 = 0f;
            Offset114 = 0f;
            PulseClock = 0;
            Kind = entry->NameSide3C;
            if (!(SystemNameScale >= 0f))
            {
                using var ini = new EnbIniClass();
                ini.LoadFile(EnbGameFiles.Factory, "galaxy_map_c.ini");
                float scale = ini.GetFloat("GalaxyMap"u8, "SystemNameScale"u8, 0.3f);
                SystemNameScale = scale;
                if (!(scale >= Epsilon))
                {
                    EnbRetailReport.ReportFailIfTriggered(0x00B9EB5C, 0x00B9EB80, 0x41);
                    SystemNameScale = 0.3f;
                }
            }
            var text = new EnbInterfaceTextElementRenderObj("GALAXY_MAP_SYSTEM_NAME\0"u8, null, null);
            text.AddRef();
            NameElement?.ReleaseRef();
            NameElement = text;
            text.ReleaseRef();
            NameElement.SetTextWidgetText(new ReadOnlySpan<byte>(entry->Name10.CStr(), (int)entry->Name10.Length + 1), 0);
            var n = NameElement;
            n.Colour494.X = Colour.X;
            n.Colour494.Y = Colour.Y;
            n.Colour494.Z = Colour.Z;
            n.Colour4A4 = n.Colour494;
            NameElement.SetTextScale(SystemNameScale);
            NameElement.Field450 = 1;
            switch (Kind)
            {
                case 0:
                    NameElement.Style.Dword2C = 0;
                    NameElement.Style.Dword30 = 4;
                    break;
                case 1:
                    NameElement.Style.Dword2C = 0;
                    NameElement.Style.Dword30 = 3;
                    break;
                case 2:
                    NameElement.Style.Dword2C = 2;
                    NameElement.Style.Dword30 = 0;
                    break;
                case 3:
                    NameElement.Style.Dword2C = 1;
                    NameElement.Style.Dword30 = 0;
                    break;
            }
            var texture = EnbW3DAssetManager.Instance!.GetTexture("sm_system00.tga", 1, 0, true);
            texture?.AddRef();
            IconTexture?.ReleaseRef();
            IconTexture = texture;
            texture?.ReleaseRef();
            var material = new EnbVertexMaterialClass();
            material.AddRef();
            IconMaterial?.ReleaseRef();
            IconMaterial = material;
            material.ReleaseRef();
            IconMaterial.SetAmbient(new Vector3(0f, 0f, 0f));
            IconMaterial.SetDiffuse(new Vector3(0f, 0f, 0f));
            IconMaterial.SetSpecular(new Vector3(0f, 0f, 0f));
            IconMaterial.SetEmissive(Colour);
            IconMaterial.Dirty = true;
            IconMaterial.Lighting = true;
            EnbRenderObjectInstanceLocal.MarkMaterialInstanceLocal(IconMaterial);
            var v = new Vector2(-0.5f, -5.0f);
            Place(ref v, ref v, 0);
        }
        catch
        {
            // Not in retail: nobody has the object yet, so it goes with what it has.
            ReleaseRef();
            throw;
        }
    }

    /// <summary>007B3770(a, b, flag) (thiscall, RET 0xC; the jump table
    /// 007B3B48 read from client.exe), in the asm order. The flag's low byte set: the rebuild 00976760(00B9EB1C, 00B9EB20).
    /// The model's pass 0 shader (0051A650 through 00410AA0) a copy (00497330 through 00402E05) of DAT_00C01180 &amp;
    /// 0xFFF7E7FF | 0x400; the description's (+0x7C) pass 0 vertex material +0x100 (00946C80) and pass 0 stage 0 texture
    /// +0xFC (00946CC0). The material info (vt+0x1C4) null: ReportFailIfTriggered("matinfo" 00B9EBCC, galaxy_map_robj.cpp
    /// 00B9EB80, 0x100) and return. Else +0x100 referenced and appended to its vertex material vector (007B45D0 through
    /// 004023B0; the reference is the vector's), +0xFC appended to its textures (00951D50). The UVs from +0xF4: p = bit 1, q
    /// = bit 2, P = bit 1 of ~+0xF4, Q = bit 2 of ~+0xF4, each FILD and stored as a float: (p, q), (P, q), (p, Q), (P, Q);
    /// with bit 0 each pair is swapped when its two differ (FCOMP, TEST AH,0x40). +0xE4 = +0xEC = 0; the vertices
    /// vt+0x1D4(x, y, 0), each with its UV set 0 entry (0051A4F0 through 0040B5E6) and the append 00976010: (a.x, b.y),
    /// (b.x, b.y), (a.x, a.y), (b.x, a.y), read through the two pointers (007B2B30 passes one pair for both). Bits &amp;=
    /// ~0x2000, +0xE4 = 0. By +0x11C: 0 -&gt; +0x110 = a.x, +0x114 = (b.y + a.y) * 0.5f (00AE7930); 1 -&gt; b.x and the
    /// same; 2 -&gt; (a.x + b.x) * 0.5f and b.y; 3 -&gt; (a.x + b.x) * 0.5f and a.y; others leave them. Last the translation
    /// (00941E60) plus +0x110 / +0x114 (FLD, FADD, FSTP) to the text element's vt+0x54.</summary>
    public void Place(ref Vector2 a, ref Vector2 b, int flag)
    {
        if ((byte)flag != 0) Rebuild(ElementMaxPolygons, ElementMaxVertices);
        uint shader = (EnbTexturedQuadFactory.PresetShaderC01180 & 0xFFF7E7FFu) | 0x400u;
        EnbInterfaceElementGameHelpers.SetModelShader(Model!, shader, 0);
        Model!.Material!.SetVertexMaterial(IconMaterial, 0);
        Model!.Material!.SetTexture(IconTexture, 0, 0);
        var info = PeekMaterialInfo();
        if (info.IsNull)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B9EBCC, 0x00B9EB80, 0x100);
            return;
        }
        IconMaterial?.AddRef();
        info.VertexMaterials.Add(IconMaterial!);
        info.AddTexture(IconTexture!);
        int bits = FlagsF4, inverse = (byte)~FlagsF4;
        float u0 = (bits >> 1) & 1, v0 = (bits >> 2) & 1;
        float u2 = u0, v2 = (inverse >> 2) & 1;
        float u1 = (inverse >> 1) & 1, v1 = v0;
        float u3 = u1, v3 = v2;
        if ((bits & 1) != 0)
        {
            if (u0 != v0) (u0, v0) = (v0, u0);
            if (u2 != v2) (u2, v2) = (v2, u2);
            if (u1 != v1) (u1, v1) = (v1, u1);
            if (u3 != v3) (u3, v3) = (v3, u3);
        }
        FieldE4 = 0;
        FieldEC = 0;
        SetNextVertexPosition(a.X, b.Y, 0f);
        AppendWithUV(u0, v0);
        SetNextVertexPosition(b.X, b.Y, 0f);
        AppendWithUV(u1, v1);
        SetNextVertexPosition(a.X, a.Y, 0f);
        AppendWithUV(u2, v2);
        SetNextVertexPosition(b.X, a.Y, 0f);
        AppendWithUV(u3, v3);
        FieldE4 = 0;
        Bits &= ~EnbRenderObjBits.BoundsValid;
        switch (Kind)
        {
            case 0:
                Offset114 = (b.Y + a.Y) * 0.5f;
                Offset110 = a.X;
                break;
            case 1:
                Offset114 = (b.Y + a.Y) * 0.5f;
                Offset110 = b.X;
                break;
            case 2:
                Offset110 = (a.X + b.X) * 0.5f;
                Offset114 = b.Y;
                break;
            case 3:
                Offset110 = (a.X + b.X) * 0.5f;
                Offset114 = a.Y;
                break;
        }
        ValidateTransform();
        var t = new Vector3(Transform.M14, Transform.M24, Transform.M34);
        t.X = t.X + Offset110;
        t.Y = t.Y + Offset114;
        NameElement!.SetPosition(t);
    }

    /// <summary>The UV set 0 entry of the next vertex (0051A4F0 with create, the two floats stored), then 00976010.</summary>
    private void AppendWithUV(float u, float v)
    {
        var uv = EnbInterfaceElementGameHelpers.GetUVArray(Model!.Material!, 0, true)!;
        uv[FieldE0].X = u;
        uv[FieldE0].Y = v;
        AppendVertex();
    }

    /// <summary>The destructor 007B3100 (vt+4 007B30D0 frees after it with bit 0): the vtables; +0x100, then +0xFC, then
    /// +0xF8 released (each when set, slot 0 at zero) and cleared; the element's destructor 009767F0.</summary>
    protected override void Destruct()
    {
        IconMaterial?.ReleaseRef();
        IconMaterial = null;
        IconTexture?.ReleaseRef();
        IconTexture = null;
        NameElement?.ReleaseRef();
        NameElement = null;
        base.Destruct();
    }

    /// <summary>Render 007B32E0(rinfo) (vt+0x24; thiscall, RET 4): +0x118 not 0 -&gt; +0x118 = (+0x118 - DAT_00BFAE40)
    /// + DAT_00BFAE3C (unsigned); r = that % 1000 (DIV); r above 500 -&gt; 1000 - r; f = (FILD r * 0.002f (00AFEB70)) *
    /// 0.75f (00AFF7EC); per channel c of +0x104.. (-c * f) + c (FLD, FCHS, FMUL ST1, FADD, FSTP) into a local;
    /// 0092EF70(+0x100, the local) (the emissive); the text element's +0x494..+0x49C = the local, +0x4A4..+0x4B0 =
    /// +0x494..+0x4A0. Then the element's Render 00975E30.</summary>
    public override void Render(ref EnbRenderInfoClass rinfo)
    {
        if (PulseClock != 0)
        {
            var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
            uint clock = (PulseClock - dx8.PreviousTextureClock) + dx8.TextureClock;
            PulseClock = clock;
            uint r = clock % 1000;
            if ((int)r > 500) r = 1000 - r;
            float f = (float)(int)r * PulseScale;
            f = f * PulseDepth;
            var local = new Vector3((-Colour.X * f) + Colour.X, (-Colour.Y * f) + Colour.Y, (-Colour.Z * f) + Colour.Z);
            IconMaterial!.SetEmissive(local);
            var n = NameElement!;
            n.Colour494.X = local.X;
            n.Colour494.Y = local.Y;
            n.Colour494.Z = local.Z;
            n.Colour4A4 = n.Colour494;
        }
        base.Render(ref rinfo);
    }

    /// <summary>007B3440(the places of its sectors) (thunk, RET 4): the icon spans them all, 1 more on each side and then an eighth of that on each side; its flags say whether the place that
    /// is farthest from the middle lies right (above 0, bit 1) and down (below 0, bit 2). Retail works out the distance of the one it holds instead of the next one, so the first place stays
    /// (unless a number is none). Without any: the pair of the constructor. Then <see cref="Place"/> with new corners.</summary>
    public void Span(ReadOnlySpan<Vector3> places)
    {
        if (places.IsEmpty)
        {
            var none = new Vector2(-0.5f, -5f);
            Place(ref none, ref none, 1);
            return;
        }
        int far = 0;
        float left = places[0].X, right = left, down = places[0].Y, up = down;
        float most = MathF.Abs(places[0].Y) + MathF.Abs(places[0].X);
        for (int i = 1; i < places.Length; i++)
        {
            var p = places[i];
            if (left > p.X) left = p.X;
            else if (!(right >= p.X)) right = p.X;
            if (down > p.Y) down = p.Y;
            else if (!(up >= p.Y)) up = p.Y;
            float distance = MathF.Abs(places[far].Y) + MathF.Abs(places[far].X);
            if (!(most >= distance))
            {
                most = distance;
                far = i;
            }
        }
        FlagsF4 = (byte)((FlagsF4 & 0xF9) | (places[far].X > 0f ? 2 : 0) | (places[far].Y >= 0f ? 0 : 4));
        Vector2 a = new(left - 1f, down - 1f), b = new(right + 1f, up + 1f);
        float wide = (b.X - a.X) * 0.125f, high = (b.Y - a.Y) * 0.125f;
        a = new Vector2(a.X - wide, a.Y - high);
        b = new Vector2(b.X + wide, b.Y + high);
        Place(ref a, ref b, 1);
    }

    /// <summary>007B3690(on) (thunk, RET 4): it pulses (<see cref="Render"/>), or stops and has its colour again (0092EF70).</summary>
    public void SetPulse(bool on)
    {
        if (on)
        {
            if (PulseClock == 0) PulseClock = 1;
        }
        else if (PulseClock != 0)
        {
            PulseClock = 0;
            IconMaterial!.SetEmissive(Colour);
        }
    }

    /// <summary>007B3700(on) (thunk, RET 4): its name comes (shown, and state 0 when it was 2), or goes (state 2).</summary>
    public void ShowName(bool on)
    {
        if (on)
        {
            NameElement!.SetHidden(false);
            if (NameElement!.Field440 == 2) NameElement!.RestartText(0);
        }
        else if (NameElement!.Field440 != 2) NameElement!.RestartText(2);
    }

    /// <summary>vt+0x34 = 007B3260(scene): the text element's Set_Hidden(0) (vt+0x184), 006CE7D0(0) (<see
    /// cref="EnbInterfaceTextElementRenderObj.RestartText"/>), its vt+0x34(scene); then this one's 00942140(scene).</summary>
    public override void AddToScene(IEnbSceneClass scene)
    {
        NameElement!.SetHidden(false);
        NameElement!.RestartText(0);
        NameElement!.AddToScene(scene);
        base.AddToScene(scene);
    }

    /// <summary>vt+0x38 = 007B32B0: the text element's vt+0x38, then this one's 00942160.</summary>
    public override void RemoveFromScene()
    {
        NameElement!.RemoveFromScene();
        base.RemoveFromScene();
    }

    /// <summary>vt+0x54 = 007B31F0(p): 00941CF0(p); the translation (00941E60: Validate_Transform, +0x28 / +0x38 /
    /// +0x48) into a local; x = x + +0x110, y = y + +0x114 (FLD, FADD, FSTP); the text element's vt+0x54(the
    /// local).</summary>
    public override void SetPosition(Vector3 p)
    {
        base.SetPosition(p);
        ValidateTransform();
        var t = new Vector3(Transform.M14, Transform.M24, Transform.M34);
        t.X = t.X + Offset110;
        t.Y = t.Y + Offset114;
        NameElement!.SetPosition(t);
    }
}
