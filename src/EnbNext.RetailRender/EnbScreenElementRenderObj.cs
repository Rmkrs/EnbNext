using System.Numerics;

namespace EnbNext.RetailRender;

/// <summary>The screen-space UI element (vtables 00B1281C / 00B12808 at +8 / 00B12804 at +0x10; 0xF8 bytes) on the walled
/// UI element 00976320: positions given in screen fractions (0..1, y down) are stored in clip space, y scaled by the
/// aspect +0xF4. Retail builds it only through its subclass <see cref="EnbScreenSpriteRenderObj"/> (whose constructors
/// inline this one); the vtable 00B1281C is referenced only by its destructor 00974C90 and its Clone 00974C30. Slots that
/// differ from the element's 00B12A44: vt+4 00974C90 (the vtables, then the element's 009767F0), Clone 00974C30, Class_ID
/// 00974C80 (0xA), vt+0x54 00976FE0, vt+0x1D0 00977020, vt+0x1D4 00976F30, vt+0x1D8 00976F90, vt+0x1E4 00974BD0 and the
/// added slot vt+0x1E8 00974BC0. Port only: nothing live builds it.</summary>
public class EnbScreenElementRenderObj : EnbInterfaceElementRenderObj
{
    /// <summary>+0xF4: the aspect y positions are scaled by (1.0f from the subclass constructors; vt+0x1E8 sets it).</summary>
    public float Aspect;

    /// <summary>The inlined constructor: the element 00976320(maxPolygons, maxVertices); the subclass constructors then
    /// write +0xF4 and the vtables.</summary>
    protected EnbScreenElementRenderObj(int maxPolygons, int maxVertices) : base(maxPolygons, maxVertices) { }

    /// <summary>The copy inside Clone 00974C30: the element copy 00976590 (which carries the source's +0xF4 through
    /// <see cref="CopyDwordF4From"/>), then +0xF4 = the source's +0xF4 again, then the vtables.</summary>
    protected EnbScreenElementRenderObj(EnbScreenElementRenderObj source) : base(source)
    {
        Aspect = source.Aspect;
    }

    /// <summary>00976590's +0xF4 dword: this object's aspect takes the source's (its aspect when the source is a
    /// screen element, else the 0 past a 0xF4-byte source).</summary>
    protected override void CopyDwordF4From(EnbInterfaceElementRenderObj source)
        => Aspect = source is EnbScreenElementRenderObj screen ? screen.Aspect : 0f;

    /// <summary>Clone 00974C30: a new 0xF8-byte object by the element copy 00976590, +0xF4 copied.</summary>
    public override EnbRenderObjClass Clone() => new EnbScreenElementRenderObj(this);

    /// <summary>Class_ID 00974C80: 0xA.</summary>
    public override int GetClassId() => 0xA;

    /// <summary>vt+0x54 = 00976FE0(p): the translation (p.X + p.X, -((+0xF4 * p.Y) + (+0xF4 * p.Y)), 0) (FLD, FADD
    /// ST0,ST0; FLD +0xF4, FMUL, FADD ST0,ST0, FCHS; p.Z is not read) given to the base's 00941CF0.</summary>
    public override void SetPosition(Vector3 p)
    {
        float x = p.X + p.X;
        float t = Aspect * p.Y;
        float y = -(t + t);
        base.SetPosition(new Vector3(x, y, 0f));
    }

    /// <summary>vt+0x1D0 = 00977020: the model's Bits |= 1, |= 2, |= 4 (three read-modify-writes); its +0x74 / +0x78 0;
    /// its Bits &amp;= ~0x10; +0xDC and +0xE0 0. Unlike the element's 0067E9A0 it neither resets the model (00975400) nor
    /// clears the pass ids.</summary>
    public override void ResetElement()
    {
        Model!.Bits |= (EnbMeshModelBits)1;
        Model!.Bits |= (EnbMeshModelBits)2;
        Model!.Bits |= (EnbMeshModelBits)4;
        var model = Model!;
        model.DynamicPolygonCount = 0;
        model.DynamicVertexCount = 0;
        Model!.Bits &= ~(EnbMeshModelBits)0x10;
        NumPolys = 0;
        FieldE0 = 0;
        TellBuiltAnew();
    }

    /// <summary>vt+0x1D4 = 00976F30(x, y, z): the next vertex (+0xE0) at ((x + x) - 1.0, +0xF4 - ((y * +0xF4) + (y *
    /// +0xF4)), 0); z is not read.</summary>
    public override void SetNextVertexPosition(float x, float y, float z)
    {
        float t = y * Aspect;
        float sy = Aspect - (t + t);
        float sx = (x + x) - 1f;
        ref var p = ref Model!.Positions![FieldE0];
        p.X = sx;
        p.Y = sy;
        p.Z = 0f;
    }

    /// <summary>vt+0x1D8 = 00976F90(i, x, y, z): vertex i as <see cref="SetNextVertexPosition"/> maps it.</summary>
    public override void SetVertexPosition(int index, float x, float y, float z)
    {
        float t = y * Aspect;
        float sy = Aspect - (t + t);
        float sx = (x + x) - 1f;
        ref var p = ref Model!.Positions![index];
        p.X = sx;
        p.Y = sy;
        p.Z = 0f;
    }

    /// <summary>vt+0x1E4 = 00974BD0: the low byte of +0xE4 &amp; 1 (MOV AL, AND EAX,1): true on an odd strip count, the
    /// opposite parity of the element's 0067EEC0, so 00976010 swaps the last two indices of the other triangles.</summary>
    public override bool IsEvenStripCount() => (FieldE4 & 1) != 0;

    /// <summary>vt+0x1E8 = 00974BC0(aspect): +0xF4 = the argument's dword.</summary>
    public virtual void SetAspect(float aspect) => Aspect = aspect;
}

/// <summary>The screen sprite (vtables 00B12618 / 00B12604 at +8 / 00B12600 at +0x10; 0xF8 bytes): a screen element
/// holding one texture drawn at its pixel size. Constructors 00974CD0 (one quad) and 00974420. Slots that differ from
/// the screen element's 00B1281C: vt+4 00974BF0 (the screen element's vtables, then the element's 009767F0: nothing
/// more to destroy), Clone 00974FF0 and Class_ID 00974BE0 (7); the +8 / +0x10 vtables hold the adjustor thunks
/// 00975070 / 00975080 to 00974BF0 and the element's remaining entries. Port only: nothing live builds it.</summary>
public class EnbScreenSpriteRenderObj : EnbScreenElementRenderObj
{
    /// <summary>DAT_00C01138 as its static initializer 0093B2C0 sets it (MOV [00C01138], 0x980B7).</summary>
    public const uint PresetShaderC01138 = 0x980B7;
    /// <summary>DAT_00C0116C as its static initializer 0093B290 sets it.</summary>
    public const uint PresetShaderC0116C = 0x94017;
    /// <summary>DAT_00C01180 as its static initializer 0093B2B0 sets it.</summary>
    public const uint PresetShaderC01180 = 0x94037;

    /// <summary>00974CD0(texture, x, y, centre, preset, white, noFormatSwitch) (thiscall, RET 0x1C): the element
    /// 00976320(2, 4); +0xF4 = 1.0f; the vtables. GetDisplayModeInfo 009178F0 (the display width / height); a texture not
    /// loaded (+0x0C) loads (00949550); sw = FILD width (+0x2C) FIDIV display width and sh = FILD height (+0x30) FIDIV
    /// display height, each stored as a float; with centre x = x - sw * 0.5f, y = y - sh * 0.5f (FMUL 00AE7930, FSUBR). The
    /// shader (its local first set by InitializeLineRenderableMaterial through 00414795, then always overwritten): with
    /// preset 00C01180; else, without noFormatSwitch and the texture's format (+0x54) one of 2, 6, 7, 9, 10, 12, 15, 16,
    /// 21..24 (the byte table 00974FD8 over format - 2 up to 0x16, the jump table 00974FD0), 00C01138; else 00C0116C. The
    /// model's Bits &amp;= ~0x10. With white: the shader &amp; 0xFFFFE7FF | 0x400 and a new vertex material (0092E8D0) with
    /// ambient, diffuse and specular 0 and emissive 1 (0092EDF0, 0092EE80, 0092EF10, 0092EFA0) on pass 0 in place
    /// (00976A60(vmat, 1, 0)), then its creator's reference released. The shader on pass 0 (0051A650 through 00410AA0); the
    /// texture slot 00976D40(texture, 0, 0); +0xE4 / +0xEC 0; four vertices through vt+0x1D4 (the screen mapping 00976F30),
    /// each with its UV set 0 entry (0051A4F0 through 0040B5E6, made by the UV array constructor 00974B70 when missing) and
    /// the append 00976010: (x, y) uv (0, 0), (sw + x, y) uv (1, 0), (x, sh + y) uv (0, 1), (sw + x, sh + y) uv (1, 1);
    /// +0xE4 0; the model's Bits |= 1, |= 2, |= 4.</summary>
    public EnbScreenSpriteRenderObj(EnbTextureClass texture, float x, float y, bool centre, bool preset, bool white,
        bool noFormatSwitch) : base(2, 4)
    {
        try
        {
            Aspect = 1f;
            var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
            int displayWidth = dx8.DisplayWidth, displayHeight = dx8.DisplayHeight;
            if (!texture.Loaded) texture.LoadForeground();
            float sw = (float)texture.Width / displayWidth;
            float sh = (float)texture.Height / displayHeight;
            if (centre)
            {
                x = x - sw * 0.5f;
                y = y - sh * 0.5f;
            }
            uint shader;
            if (preset) shader = PresetShaderC01180;
            else if (!noFormatSwitch && UsesAlphaShader(texture.Format)) shader = PresetShaderC01138;
            else shader = PresetShaderC0116C;
            Model!.Bits &= ~(EnbMeshModelBits)0x10;
            if (white)
            {
                shader = (shader & 0xFFFFE7FFu) | 0x400u;
                var vmat = new EnbVertexMaterialClass();
                vmat.SetAmbient(new Vector3(0f, 0f, 0f));
                vmat.SetDiffuse(new Vector3(0f, 0f, 0f));
                vmat.SetSpecular(new Vector3(0f, 0f, 0f));
                vmat.SetEmissive(new Vector3(1f, 1f, 1f));
                SetVertexMaterialSlot(vmat, true, 0);
                vmat.ReleaseRef();
            }
            Model!.Material!.SetShader(shader, 0);
            SetTextureSlot(texture, false, 0);
            FieldE4 = 0;
            FieldEC = 0;
            SetNextVertexPosition(x, y, 0f);
            AppendWithUV(0f, 0f);
            float x2 = sw + x;
            SetNextVertexPosition(x2, y, 0f);
            AppendWithUV(1f, 0f);
            float y2 = sh + y;
            SetNextVertexPosition(x, y2, 0f);
            AppendWithUV(0f, 1f);
            SetNextVertexPosition(x2, y2, 0f);
            AppendWithUV(1f, 1f);
            FieldE4 = 0;
            Model!.Bits |= (EnbMeshModelBits)1;
            Model!.Bits |= (EnbMeshModelBits)2;
            Model!.Bits |= (EnbMeshModelBits)4;
        }
        catch
        {
            // Not in retail: nobody has the object yet, so it goes with what it has.
            ReleaseRef();
            throw;
        }
    }

    /// <summary>00974420(name, x, y, centre, preset, white, width, height, noFormatSwitch) (thiscall, RET 0x24): the
    /// element 00976320(2, 4); +0xF4 = 1.0f; the vtables; GetDisplayModeInfo 009178F0 (the display width / height). The
    /// texture Get_Texture (DAT_00BFAEE0 vt+0x30)(name, 1, 0, 1), loaded when not (+0x0C, 00949550); its level 0 surface
    /// (0094BB50), else a new 32 x 32 SurfaceClass (0094D590) in the format 009689A0(1, 1) chooses; the surface's
    /// description (0094D720: format, width, height). A width / height of -1 takes the surface's. With centre x = x -
    /// (width / display width) * 0.5f and y likewise (FILD, FIDIV, FMUL 00AE7930, FSUBR). The tile size T = 008C8F30(the
    /// smaller of width / height (the height when not below)), 0x100 when not below 0x100 (signed); cols = width / T
    /// (IDIV) + 1 when width &amp; (T - 1), rows likewise; the element rebuilt 00976760(rows * cols * 2, rows * cols * 4)
    /// (its reset is this class's vt+0x1D0 00977020). The shader as 00974CD0 picks it, over the surface's format; the
    /// model's Bits |= 0x10 (00974CD0 clears it); white as 00974CD0; the shader on pass 0 (0051A650). Then rows from the
    /// top (row pixel 0, + T per row; the height left starts at height, - T per row), and in each row cols tiles (column
    /// pixel 0, + T; the width left starts at width, - T): tw = T below the width left, else the width left; th likewise;
    /// s = 008C8F30(tw when 008C8F30(tw) &gt; 008C8F30(th) (signed), else th); a new s x s SurfaceClass (0094D590) in the
    /// description's format, copied from the surface (0094DD30(0, 0, column pixel, row pixel, s, s)); a new TextureClass
    /// over it (0094B5B0(tileSurface, 1)) with +0x64 / +0x68 (the U / V address) 1 (clamp); the tile surface released.
    /// Floats in the asm order (x87 sequence 00974808..0097487F): u1 = tw / s; th stored as a float; v1 = th / s; dw = tw
    /// / float(display width); dh = float(th) / display height; tx = column pixel / float(display width) + x; ty =
    /// float(row pixel) / display height + y. The texture slot 00976D40(tile, 0, 0); +0xE4 / +0xEC 0; four vertices
    /// through vt+0x1D4 with their UV set 0 entries (0051A4F0 inline: 00974B70 when missing) and the append 00976010: (tx,
    /// ty) uv (0, 0), (tx + dw, ty) uv (u1, 0), (tx, ty + dh) uv (0, v1), (tx + dw, ty + dh) uv (u1, v1); +0xE4 0; the
    /// tile texture released. Last the texture and the surface released and the model's Bits |= 1, |= 2, |= 4. It draws a
    /// texture of any size as tiles of at most 256 pixels.</summary>
    public EnbScreenSpriteRenderObj(string? name, float x, float y, bool centre, bool preset, bool white, int width,
        int height, bool noFormatSwitch) : base(2, 4)
    {
        try
        {
            Aspect = 1f;
            var assets = EnbW3DAssetManager.Instance!;
            var dx8 = assets.Dx8!;
            int displayWidth = dx8.DisplayWidth, displayHeight = dx8.DisplayHeight;
            var texture = assets.GetTexture(name, 1, 0, true);
            if (!texture!.Loaded) texture.LoadForeground();
            var surface = texture.GetSurfaceLevel(0);
            if (surface.IsNull) surface = EnbSurfaceClass.Create(dx8, 0x20, 0x20, dx8.ChooseTextureFormat(1, true));
            var description = surface.GetDescription();
            if (width == -1) width = description.Width;
            if (height == -1) height = description.Height;
            if (centre)
            {
                x = x - ((float)width / displayWidth) * 0.5f;
                y = y - ((float)height / displayHeight) * 0.5f;
            }
            int tile = unchecked((int)EnbParticleBufferClass.NextPowerOfTwo(unchecked((uint)(width < height ? width : height))));
            if (tile >= 0x100) tile = 0x100;
            int cols = (width & (tile - 1)) != 0 ? width / tile + 1 : width / tile;
            int rows = (height & (tile - 1)) != 0 ? height / tile + 1 : height / tile;
            Rebuild(rows * cols * 2, rows * cols * 4);
            uint shader;
            if (preset) shader = PresetShaderC01180;
            else if (!noFormatSwitch && UsesAlphaShader(description.Format)) shader = PresetShaderC01138;
            else shader = PresetShaderC0116C;
            Model!.Bits |= (EnbMeshModelBits)0x10;
            if (white)
            {
                shader = (shader & 0xFFFFE7FFu) | 0x400u;
                var vmat = new EnbVertexMaterialClass();
                vmat.SetAmbient(new Vector3(0f, 0f, 0f));
                vmat.SetDiffuse(new Vector3(0f, 0f, 0f));
                vmat.SetSpecular(new Vector3(0f, 0f, 0f));
                vmat.SetEmissive(new Vector3(1f, 1f, 1f));
                SetVertexMaterialSlot(vmat, true, 0);
                vmat.ReleaseRef();
            }
            Model!.Material!.SetShader(shader, 0);
            int rowPixel = 0, heightLeft = height;
            for (int r = rows; r > 0; r--)
            {
                int columnPixel = 0;
                if (cols > 0)
                {
                    float rowPixelF = rowPixel;
                    int widthLeft = width;
                    for (int c = cols; c > 0; c--)
                    {
                        int tw = tile < widthLeft ? tile : widthLeft;
                        int th = tile < heightLeft ? tile : heightLeft;
                        int pa = unchecked((int)EnbParticleBufferClass.NextPowerOfTwo(unchecked((uint)th)));
                        int pb = unchecked((int)EnbParticleBufferClass.NextPowerOfTwo(unchecked((uint)tw)));
                        int s = unchecked((int)EnbParticleBufferClass.NextPowerOfTwo(unchecked((uint)(pb > pa ? tw : th))));
                        var tileSurface = EnbSurfaceClass.Create(dx8, s, s, description.Format);
                        tileSurface.Copy(dx8, 0, 0, columnPixel, rowPixel, s, s, surface);
                        var tileTexture = EnbTextureClass.CreateFromSurface(dx8, tileSurface, 1);
                        tileTexture.AddressU = 1;
                        tileTexture.AddressV = 1;
                        tileSurface.ReleaseRef();
                        float u1 = (float)tw / s;
                        float thF = th;
                        float v1 = (float)th / s;
                        float displayWidthF = displayWidth;
                        float dw = tw / displayWidthF;
                        float dh = thF / displayHeight;
                        float tx = columnPixel / displayWidthF + x;
                        float ty = rowPixelF / displayHeight + y;
                        SetTextureSlot(tileTexture, false, 0);
                        FieldE4 = 0;
                        FieldEC = 0;
                        SetNextVertexPosition(tx, ty, 0f);
                        AppendWithUV(0f, 0f);
                        float x2 = tx + dw;
                        SetNextVertexPosition(x2, ty, 0f);
                        AppendWithUV(u1, 0f);
                        float y2 = ty + dh;
                        SetNextVertexPosition(tx, y2, 0f);
                        AppendWithUV(0f, v1);
                        SetNextVertexPosition(x2, y2, 0f);
                        AppendWithUV(u1, v1);
                        FieldE4 = 0;
                        tileTexture.ReleaseRef();
                        columnPixel += tile;
                        widthLeft -= tile;
                    }
                }
                rowPixel += tile;
                heightLeft -= tile;
            }
            texture.ReleaseRef();
            surface.ReleaseRef();
            Model!.Bits |= (EnbMeshModelBits)1;
            Model!.Bits |= (EnbMeshModelBits)2;
            Model!.Bits |= (EnbMeshModelBits)4;
        }
        catch
        {
            // Not in retail: nobody has the object yet, so it goes with what it has.
            ReleaseRef();
            throw;
        }
    }

    /// <summary>The copy inside Clone 00974FF0: as the screen element's 00974C30, with this class's vtables.</summary>
    protected EnbScreenSpriteRenderObj(EnbScreenSpriteRenderObj source) : base(source) { }

    /// <summary>The format switch of 00974CD0 / 00974420 (byte table 00974FD8 over format - 2, unsigned, up to 0x16):
    /// the formats that pick 00C01138.</summary>
    public static bool UsesAlphaShader(int format) => format switch
    {
        2 or 6 or 7 or 9 or 10 or 12 or 15 or 16 or 21 or 22 or 23 or 24 => true,
        _ => false,
    };

    /// <summary>The UV set 0 entry of the next vertex (0051A4F0 with create: when the description has no set 0 array, a
    /// new one by 00974B70(VertexCount): 0x14 bytes, count 1, vtable 00AED570, VertexCount two-float entries
    /// (AllocateMemory(len * 8), 0 here), +0x10 = -1), the two dwords stored, then the append 00976010.</summary>
    private void AppendWithUV(float u, float v)
    {
        var description = Model!.Material!;
        if (description.UVArrays[0].IsNull)
        {
            description.UVArrays[0] = EnbShareBuffer<Vector2>.MakeHashed(description.VertexCount);
        }
        var uv = description.UVArrays[0]!;
        uv[FieldE0].X = u;
        uv[FieldE0].Y = v;
        AppendVertex();
    }

    /// <summary>Clone 00974FF0: a new 0xF8-byte object by the element copy 00976590, +0xF4 copied.</summary>
    public override EnbRenderObjClass Clone() => new EnbScreenSpriteRenderObj(this);

    /// <summary>Class_ID 00974BE0: 7.</summary>
    public override int GetClassId() => 7;
}
