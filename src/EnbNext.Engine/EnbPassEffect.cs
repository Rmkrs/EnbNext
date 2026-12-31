using System.Numerics;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The 0x174 PassEffect (vtable 00B00184, eff_pass.cpp 00B93918; constructor 006ED6C0 over 006E7540) effect class
/// 9 (006EB9B0) makes: +0xD8 its material pass (a reference held), +0xDC..+0xE8 the two stages' scale pairs, +0xEC / +0xF0
/// the two projection mappers (009809E0 over the pass material's stage mappers), +0xF4 / +0x134 two 4x4 matrices (the
/// identity). +0x7C bit 9 HideBaseMesh, 10 ResetMappers, 11 / 12 Projection0Axis Y / Z, 13 Projection0WorldScale, 14
/// Projection0BoxScale, 15 / 16 Projection1Axis Y / Z, 17 Projection1WorldScale, 18 Projection1BoxScale. Slots: vt+0
/// 006EDA30 (006EDA60; chunk 3's destructors), vt+8 006EDB70, vt+0x18 006EDC00, vt+0x1C 006EE260 and vt+0x20 006EEB90; the
/// rest are the source-object base's.</summary>
public sealed class EnbPassEffect : EnbEffectSourceObjectBase
{
    /// <summary>+0xD8: the material pass.</summary>
    public EnbMaterialPassClass? Pass;
    /// <summary>+0xDC / +0xE0: stage 0's scale pair (0, 0 from the constructor).</summary>
    public Vector2 StageScale0;
    /// <summary>+0xE4 / +0xE8: stage 1's scale pair (0, 0 from the constructor).</summary>
    public Vector2 StageScale1;
    /// <summary>+0xEC: stage 0's projection mapper (null without Projection0Axis).</summary>
    public EnbNestedMatrixMapperClass? Projector0;
    /// <summary>+0xF0: stage 1's projection mapper (null without Projection1Axis).</summary>
    public EnbNestedMatrixMapperClass? Projector1;

    /// <summary>The destructor 006EDA60 (fastcall; vt+0 006EDA30 over it), in its order: the two mappers at +0xEC through
    /// __ehvec_dtor 00A26564(+0xEC, 4, 2, 006EEE40), which walks them from the last: +0xF0, then +0xEC, each released (+4
    /// - 1, vt+0 at 0) and 0 when set; +0xD8 released and 0; the source-object part (the +0xC4 chain, the +0x84
    /// listener); 006E6930.</summary>
    protected internal override void Destruct()
    {
        if (Projector1 is { } p1)
        {
            p1.ReleaseRef();
            Projector1 = null;
        }
        if (Projector0 is { } p0)
        {
            p0.ReleaseRef();
            Projector0 = null;
        }
        Pass?.ReleaseRef();
        Pass = null;
        DestructSourcePart();
        DestructBase();
    }
    /// <summary>+0xF4..+0x130: stage 0's 4x4 (the identity from the constructor).</summary>
    public Matrix4x4 Projection0 = Matrix4x4.Identity;
    /// <summary>+0x134..+0x170: stage 1's 4x4 (the identity from the constructor).</summary>
    public Matrix4x4 Projection1 = Matrix4x4.Identity;

    /// <summary>006ED6C0(client, id, start, duration, cycle, &amp;pass, projection0, projection1) (thiscall), in its
    /// order: 006E7540; +0xD8 = the pass (reference + 1 when set); the two mapper pointers 0 (ConstructFixedStrideArray),
    /// the two 4x4s; the vtable 00B00184; the scale pairs 0 and the 4x4s the identity; +0x7C |= 0x80. Projection0: m = the
    /// pass's vertex material (+0x2C); a new 0xA8 mapper 009809E0(m +0x20, stage 0) into a stack pointer (006EEDF0),
    /// referenced and stored at +0xEC (the old one released), the stack pointer released; its +0x10 (type) = 0; m +0x6C =
    /// 1; +0xEC referenced, m +0x20 released and set to it. Projection1 the same with m +0x24, stage 1 and +0xF0. A null
    /// pass or vertex material is read through (retail faults there).</summary>
    public EnbPassEffect(IEnbGameObjectClient? client, uint id, uint startTime, uint duration, uint cycleTime,
        EnbMaterialPassClass? pass, bool projection0, bool projection1)
        : base(client, id, startTime, duration, cycleTime)
    {
        Pass = pass;
        pass?.AddRef();
        StageScale0 = Vector2.Zero;
        StageScale1 = Vector2.Zero;
        Projection0 = Matrix4x4.Identity;
        Projection1 = Matrix4x4.Identity;
        Flags |= 0x80;
        if (projection0)
        {
            var material = Pass!.Material!;
            Projector0 = Project(material, 0, Projector0);
        }
        if (projection1)
        {
            var material = Pass!.Material!;
            Projector1 = Project(material, 1, Projector1);
        }
    }

    private static EnbNestedMatrixMapperClass Project(EnbVertexMaterialClass material, int stage, EnbNestedMatrixMapperClass? old)
    {
        var made = new EnbNestedMatrixMapperClass(material.Mappers[stage], (uint)stage);
        var temporary = made;
        made.AddRef();
        old?.ReleaseRef();
        var slot = made;
        temporary.ReleaseRef();
        slot.Type = 0;
        material.Dirty = true;
        slot.AddRef();
        material.Mappers[stage]?.ReleaseRef();
        material.Mappers[stage] = slot;
        return slot;
    }

    /// <summary>006EDBB0(&amp;pair, stage) (thiscall): stage above 1 (unsigned) -&gt; ReportFailIfTriggered(&quot;stage &gt; 1&quot;
    /// 00B9390C, 00B93918, 0x45) and return; else +0xDC + stage * 8 = the pair.</summary>
    public void SetStageScale(in Vector2 pair, uint stage)
    {
        if (stage > 1)
        {
            EnbClientGameObject.ReportFailIfTriggered?.Invoke(0x00B9390C, 0x00B93918, 0x45);
            return;
        }
        if (stage == 0) StageScale0 = pair;
        else StageScale1 = pair;
    }

    /// <summary>DAT_00AE7930 (0.5f).</summary>
    private const float Half = 0.5f;
    /// <summary>DAT_00AE7964 (2.0f).</summary>
    private const float Two = 2f;

    /// <summary>vt+0x18 006EDC00 (fastcall), in the asm order: 006E7850; +0x7C bit 10 (ResetMappers): the pass's vertex
    /// material's eight stage mappers (+0x20..+0x3C) each vt+0x18 (Reset) when set. With a source (+0x80): its render object
    /// (006F3BC0, referenced); none -&gt; nothing more. No render hook (+0x88) -&gt;
    /// ReportFailIfTriggered(&quot;rend_hook&quot; 00B93948, 00B93918, 0x59), the object released, return. Else 006BB8E0(hook,
    /// &amp;+0xD8, bit 9 (HideBaseMesh)); per stage with a projection mapper (+0xEC / +0xF0) <see cref="BuildProjection"/>
    /// into +0xF4 / +0x134; the object released.</summary>
    protected internal override void Activate()
    {
        base.Activate();
        if (((Flags >> 10) & 1) != 0)
        {
            var mappers = Pass!.Material!.Mappers;
            for (int i = 0; i < 8; i++) mappers[i]?.Reset(EnbTextureMapperClass.ConstructionTime());
        }
        if (Source is not { } source) return;
        var robj = source.RenderObject;
        robj?.AddRef();
        if (robj is null) return;
        if (robj.Hook is null)
        {
            EnbClientGameObject.ReportFailIfTriggered?.Invoke(0x00B93948, 0x00B93918, 0x59);
            robj.ReleaseRef();
            return;
        }
        ((EnbGameObjectRenderHook)robj.Hook).AddPass(Pass, ((Flags >> 9) & 1) != 0);
        if (Projector0 is not null)
            Projection0 = BuildProjection(robj, StageScale0, (Flags >> 13) & 1, (Flags >> 14) & 1, (Flags >> 12) & 1, (Flags >> 11) & 1);
        if (Projector1 is not null)
            Projection1 = BuildProjection(robj, StageScale1, (Flags >> 17) & 1, (Flags >> 18) & 1, (Flags >> 16) & 1, (Flags >> 15) & 1);
        robj.ReleaseRef();
    }

    /// <summary>One stage of 006EDC00 (006EDD06..006EDEEF / 006EDEEF..006EE0DC): the half widths x, y from the stage's scale
    /// pair s: WorldScale: x = s.x * 0.5f (00AE7930), y = x. BoxScale: e = the object's box extent (vt+0xF4, +0xC): axis Z x =
    /// s.x * e.y, y = s.y * e.x; axis Y x = s.x * e.x, y = s.y * e.z; else x = s.x * e.y, y = s.y * e.z. Else (cylinder) the
    /// radius FSQRT of the float sum of two squares (Z: e.x, e.y; Y: e.z, e.x; else e.z, e.y), stored as a float, times s.x; y
    /// = x. The 4x4: the identity, then [0,0] = 2.0f (00AE7964) / (x - -x), [0,3] = -((-x + x) / (x - -x)), [1,1] = 2.0f / (y
    /// - -y), [1,3] = -((-y + y) / (y - -y)), [2,2] = 0xC00E38E4, [2,3] = 0xBF9C71C7.</summary>
    public static Matrix4x4 BuildProjection(EnbRenderObjClass robj, Vector2 s, uint world, uint box, uint axisZ, uint axisY)
    {
        float x, y;
        if (world != 0)
        {
            x = s.X * Half;
            y = x;
        }
        else if (box != 0)
        {
            var e = robj.GetBoundingBox().Extent;
            if (axisZ != 0)
            {
                x = s.X * e.Y;
                y = s.Y * e.X;
            }
            else if (axisY != 0)
            {
                x = s.X * e.X;
                y = s.Y * e.Z;
            }
            else
            {
                x = s.X * e.Y;
                y = s.Y * e.Z;
            }
        }
        else
        {
            var e = robj.GetBoundingBox().Extent;
            float a, b;
            if (axisZ != 0)
            {
                a = e.X * e.X;
                b = e.Y * e.Y;
            }
            else if (axisY != 0)
            {
                a = e.Z * e.Z;
                b = e.X * e.X;
            }
            else
            {
                a = e.Z * e.Z;
                b = e.Y * e.Y;
            }
            float sum = a + b;
            float r = MathF.Sqrt(sum);
            x = r * s.X;
            y = x;
        }
        var m = Matrix4x4.Identity;
        float d = x - -x;
        m.M11 = Two / d;
        m.M14 = -((-x + x) / d);
        float g = y - -y;
        m.M22 = Two / g;
        m.M24 = -((-y + y) / g);
        m.M33 = BitConverter.UInt32BitsToSingle(0xC00E38E4u);
        m.M34 = BitConverter.UInt32BitsToSingle(0xBF9C71C7u);
        return m;
    }

    /// <summary>DAT_00AE784C (-1.0f).</summary>
    private const float MinusOne = -1f;

    /// <summary>vt+0x1C 006EE260 (fastcall), in the asm order: 006E7870; no camera (+0x50) -&gt;
    /// ReportFailIfTriggered(&quot;!Camera&quot; 00B92E20, 00B93918, 0xC4) and return. Bit 9 (HideBaseMesh) with a source: its
    /// render object (006F3BC0, referenced), when set 006EECD0(it, 1), released. Stage 0 with +0xEC: the pass's stage 0 texture
    /// (+8); none -&gt; ReportFailIfTriggered(&quot;!texture&quot; 00B76BE0, 00B93918, 0xD2) and return; its width (+0x2C); the
    /// camera's Validate_Transform (vt+0x4C) and its +0x1C..+0x48; the basis <see cref="StageZeroBasis"/>; 008C2BD0 of it, times
    /// the camera (008C2CD0), +0xF4 times that (008DECC0), 0097F7A0(+0xEC, it, FILD width). Stage 1 with +0xF0 the same with the
    /// stage 1 texture (+0xC, line 0xEE), <see cref="StageOneBasis"/> and +0x134.</summary>
    protected internal override void Update()
    {
        base.Update();
        if (Camera is null)
        {
            EnbClientGameObject.ReportFailIfTriggered?.Invoke(0x00B92E20, 0x00B93918, 0xC4);
            return;
        }
        if (((Flags >> 9) & 1) != 0 && Source is { } source)
        {
            var robj = source.RenderObject;
            robj?.AddRef();
            if (robj is not null) SetEmittersInvisible(robj, true);
            robj?.ReleaseRef();
        }
        if (Projector0 is { } projector0)
        {
            var texture = Pass!.Textures[0];
            if (texture is null)
            {
                EnbClientGameObject.ReportFailIfTriggered?.Invoke(0x00B76BE0, 0x00B93918, 0xD2);
                return;
            }
            int width = texture.Width;
            var camera = (EnbRenderObjClass)Camera;
            camera.ValidateTransform();
            var cameraTransform = camera.Transform;
            var basis = StageZeroBasis(SourceTransform, Flags);
            var view = EnbMatrix3D.MultiplyTransform(basis.OrthonormalInverse(), cameraTransform);
            var projection = EnbTexProjectClass.MultiplyProjection(Projection0, view);
            projector0.SetProjection(projection, (float)width);
        }
        if (Projector1 is { } projector1)
        {
            var texture = Pass!.Textures[1];
            if (texture is null)
            {
                EnbClientGameObject.ReportFailIfTriggered?.Invoke(0x00B76BE0, 0x00B93918, 0xEE);
                return;
            }
            int width = texture.Width;
            var camera = (EnbRenderObjClass)Camera;
            camera.ValidateTransform();
            var cameraTransform = camera.Transform;
            var basis = StageOneBasis(SourceTransform, Flags);
            var view = EnbMatrix3D.MultiplyTransform(basis.OrthonormalInverse(), cameraTransform);
            var projection = EnbTexProjectClass.MultiplyProjection(Projection1, view);
            projector1.SetProjection(projection, (float)width);
        }
    }

    /// <summary>Stage 0's basis of 006EE260 (006EE3EA..006EE576) from the source transform s, k = -1.0f (00AE784C), the
    /// translation kept: bit 12 (axis Z): column 0 = s column 1 * k, column 1 = s column 0, column 2 as it is; bit 11
    /// (axis Y): column 0 as it is, column 1 = s column 2, column 2 = s column 1 * k; else column 0 = s column 1 * k,
    /// column 1 = s column 2, column 2 = s column 0 * k.</summary>
    public static EnbMatrix3D StageZeroBasis(in EnbMatrix3D s, uint flags)
    {
        var m = s;
        if (((flags >> 12) & 1) != 0)
        {
            m.M11 = s.M12 * MinusOne; m.M12 = s.M11;
            m.M21 = s.M22 * MinusOne; m.M22 = s.M21;
            m.M31 = s.M32 * MinusOne; m.M32 = s.M31;
        }
        else if (((flags >> 11) & 1) != 0)
        {
            m.M12 = s.M13; m.M13 = s.M12 * MinusOne;
            m.M22 = s.M23; m.M23 = s.M22 * MinusOne;
            m.M32 = s.M33; m.M33 = s.M32 * MinusOne;
        }
        else
        {
            m.M11 = s.M12 * MinusOne; m.M12 = s.M13; m.M13 = s.M11 * MinusOne;
            m.M21 = s.M22 * MinusOne; m.M22 = s.M23; m.M23 = s.M21 * MinusOne;
            m.M31 = s.M32 * MinusOne; m.M32 = s.M33; m.M33 = s.M31 * MinusOne;
        }
        return m;
    }

    /// <summary>Stage 1's basis of 006EE260 (006EE6E5..006EE7AA): the source transform rotated in place: bit 16 (axis Z)
    /// 006EEAF0(-1.0f, 0); bit 15 (axis Y) 006EE9B0(1.0f, 0); else 006EE9B0(1.0f, 0) then 006EEA50(-1.0f, 0).</summary>
    public static EnbMatrix3D StageOneBasis(in EnbMatrix3D s, uint flags)
    {
        var m = s;
        if (((flags >> 16) & 1) != 0) RotateZ(ref m, -1f, 0f);
        else if (((flags >> 15) & 1) != 0) RotateX(ref m, 1f, 0f);
        else
        {
            RotateX(ref m, 1f, 0f);
            RotateY(ref m, -1f, 0f);
        }
        return m;
    }

    /// <summary>006EE9B0(s, c) (thiscall, RET 8): per row a = column 1, b = column 2 (both read first): column 1 = b *
    /// s + a * c, column 2 = b * c - a * s.</summary>
    public static void RotateX(ref EnbMatrix3D m, float s, float c)
    {
        float a = m.M12, b = m.M13;
        m.M12 = b * s + a * c; m.M13 = b * c - a * s;
        a = m.M22; b = m.M23;
        m.M22 = b * s + a * c; m.M23 = b * c - a * s;
        a = m.M32; b = m.M33;
        m.M32 = b * s + a * c; m.M33 = b * c - a * s;
    }

    /// <summary>006EEA50(s, c) (thiscall, RET 8): per row a = column 0, b = column 2: column 0 = a * c - b
    /// * s, column 2 = a * s + b * c.</summary>
    public static void RotateY(ref EnbMatrix3D m, float s, float c)
    {
        float a = m.M11, b = m.M13;
        m.M11 = a * c - b * s; m.M13 = a * s + b * c;
        a = m.M21; b = m.M23;
        m.M21 = a * c - b * s; m.M23 = a * s + b * c;
        a = m.M31; b = m.M33;
        m.M31 = a * c - b * s; m.M33 = a * s + b * c;
    }

    /// <summary>006EEAF0(s, c) (thiscall, RET 8): per row a = column 0, b = column 1: column 0 = b
    /// * s + a * c, column 1 = b * c - a * s.</summary>
    public static void RotateZ(ref EnbMatrix3D m, float s, float c)
    {
        float a = m.M11, b = m.M12;
        m.M11 = b * s + a * c; m.M12 = b * c - a * s;
        a = m.M21; b = m.M22;
        m.M21 = b * s + a * c; m.M22 = b * c - a * s;
        a = m.M31; b = m.M32;
        m.M31 = b * s + a * c; m.M32 = b * c - a * s;
    }

    /// <summary>vt+0x20 006EEB90 (fastcall): with a source (+0x80) its render object (006F3BC0, referenced); set:
    /// 006EECD0(it, 0); no render hook (+0x88) -&gt; ReportFailIfTriggered(&quot;rend_hook&quot; 00B93948, 00B93918, 0x115),
    /// released, return; else 006BBA20(hook, &amp;+0xD8); released.</summary>
    protected internal override void Deactivate()
    {
        if (Source is not { } source) return;
        var robj = source.RenderObject;
        robj?.AddRef();
        if (robj is not null)
        {
            SetEmittersInvisible(robj, false);
            if (robj.Hook is null)
            {
                EnbClientGameObject.ReportFailIfTriggered?.Invoke(0x00B93948, 0x00B93918, 0x115);
                robj.ReleaseRef();
                return;
            }
            ((EnbGameObjectRenderHook)robj.Hook).RemovePass(Pass);
        }
        robj?.ReleaseRef();
    }

    /// <summary>006EECD0(&amp;robj, flag) (cdecl): none -&gt; ReportFailIfTriggered(&quot;!robj&quot; 00B7200C, 00B93918, 0x120).
    /// Class_ID 0xF (a particle emitter): its +0xFC (invisible) = flag. Else each sub-object (vt+0x60 count, vt+0x64(i) referenced)
    /// recursed and released.</summary>
    public static void SetEmittersInvisible(EnbRenderObjClass? robj, bool flag)
    {
        if (robj is null)
        {
            EnbClientGameObject.ReportFailIfTriggered?.Invoke(0x00B7200C, 0x00B93918, 0x120);
            return;
        }
        if (robj.GetClassId() == 0xF)
        {
            ((EnbParticleEmitterClass)robj).Invisible = flag;
            return;
        }
        int count = robj.GetNumSubObjects();
        for (int i = 0; i < count; i++)
        {
            var sub = robj.GetSubObject(i);
            SetEmittersInvisible(sub, flag);
            sub?.ReleaseRef();
        }
    }

    /// <summary>vt+8 006EDB70(out) (thiscall, RET 4): the translation of the source transform (+0xA0, +0xB0, +0xC0).</summary>
    public Vector3 GetPosition() => new(SourceTransform.M14, SourceTransform.M24, SourceTransform.M34);

    public override System.Numerics.Vector3 PlaceFor(System.Numerics.Vector3 p) => GetPosition();

    /// <summary>The axis names of 00B92E68 (009CB2E0): X 0, Y 1, Z 2.</summary>
    public static readonly byte[][] AxisNames = ["X"u8.ToArray(), "Y"u8.ToArray(), "Z"u8.ToArray()];

    /// <summary>DAT_00AE7240 (1.0f).</summary>
    private const float One = 1f;

    /// <summary>Effect class 9 006EB9B0(ini, section, id, start, duration, cycle, client, scale, hsv) (cdecl), in the asm order. Swatch
    /// (IniGetString, 0xFB bytes), ResetMappers and HideBaseMesh (009CB860, false), whether Projection0Axis / Projection1Axis entries
    /// exist (009C8FD0). No swatch: ReportAssertionFailure(&quot;0&quot; 00B92F90, 0x610), LogErrorMessage(0x611, &quot;No Swatch
    /// specified in effect.ini for PassEffect %d&quot). Else the file &quot;%s.w3d&quot; (00B84AE0) of it; the asset manager's
    /// vt+0x78(swatch, 1.0f, hsv) (the scale argument is not used); none -&gt; vt+8 (Load_3D_Assets) of the file and vt+0x78 again; still
    /// none -&gt; the assert line 0x60B and the log 0x60C (&quot;Could not create swatch %s from file %s for PassEffect %d&quot). A
    /// swatch whose Class_ID (vt+0xC) is 0 (a mesh): its model's (+0x8C) current description (+0x7C) gives the pass (a new 0092E620 held
    /// in the stack pointer): stage 0 / 1 textures (+0x74 / +0x78, 0092E800), the shader (+0x94, 0092E840); without ResetMappers and both
    /// projections its vertex material (+0xA4, 0092E860), else a new one (0092E8D0) assigned from it (0092EB90), set and released; either
    /// way the pass +0x30 = 0. Another Class_ID: the assert line 0x604 and the log 0x605 (&quot;Swatch %s for PassEffect %d is not a
    /// mesh!&quot). The swatch released. Still no pass: a new one with stage 0 = Get_Texture(&quot;missingtexture.tga&quot; 0, 0, 1)
    /// (vt+0x30, released after), the shader DAT_00C01140, the material 00930F60(1) (with ResetMappers or a projection a new one assigned
    /// from it, the preset released), set and released. The 0x174 effect 006ED6C0(client, id, start, duration, cycle, &amp;pass,
    /// projection0, projection1); +0x7C bit 9 = HideBaseMesh, bit 10 = ResetMappers. Per projection stage: the axis (009CB2E0 over
    /// 00B92E68, default 0): 1 sets the Y bit and clears the Z bit, 2 clears Y and sets Z, else both cleared; the pair (0, 0); a
    /// WorldScale entry -&gt; its bit and x = its float (1.0); else a BoxScale entry -&gt; its bit, v = 009CBF60 (1, 1), x = 1.0f / v.x
    /// and y = 1.0f / v.y, each 0 when the divisor is 0.0f or unordered (FCOMP, TEST AH,0x40); else x = 1.0f / CylinderScale (1.0), 0 the
    /// same way (FCOM); 006EDBB0(pair, stage). The stack pointer's reference released last. The %d of the three log lines is EDI, the
    /// section's address in retail; the port's section is a span with no address and no stable per-object identity number, so the number
    /// printed there is 0 (SectionNumber).</summary>
    public static EnbPassEffect CreateFromDefinition(EnbIniClass ini, ReadOnlySpan<byte> section, uint id,
        uint startTime, uint duration, uint cycleTime, IEnbGameObjectClient? client, float scale, ReadOnlySpan<float> hsv)
    {
        EnbMaterialPassClass? pass = null;
        Span<byte> swatchText = stackalloc byte[0xFB];
        ini.GetString(section, "Swatch"u8, ""u8, swatchText);
        bool resetMappers = ini.GetBool(section, "ResetMappers"u8, false);
        bool hideBaseMesh = ini.GetBool(section, "HideBaseMesh"u8, false);
        bool projection0 = ini.FindEntry(section, "Projection0Axis"u8) is not null;
        bool projection1 = ini.FindEntry(section, "Projection1Axis"u8) is not null;
        // %d of 0x605 / 0x60C / 0x611: retail prints EDI, the section buffer's address, as a number. The section here has
        // no address and no stable per-object identity number, so 0 is printed in its place.
        const uint SectionNumber = 0;
        if (swatchText[0] == 0)
        {
            EnbClientGameObject.ReportAssertionFailure?.Invoke(0x00B6E944, 0x00B92F90, 0x610);
            EnbEffectFactory.LogErrorMessage(0x611, 0x00B93694, SectionNumber);        // "No Swatch specified in effect.ini for PassEffect %d"
        }
        else
        {
            string swatch = System.Text.Encoding.Latin1.GetString(swatchText[..EnbIniClass.StrLen(swatchText)]);
            string file = swatch + ".w3d";
            var assets = EnbW3DAssetManager.Instance!;
            var robj = EnbBaseAssetRenderObjectFactory.CreateRenderObj(assets, swatch, 1f, hsv);
            if (robj is null)
            {
                assets.Load3DAssets(file);
                robj = EnbBaseAssetRenderObjectFactory.CreateRenderObj(assets, swatch, 1f, hsv);
            }
            if (robj is null)
            {
                EnbClientGameObject.ReportAssertionFailure?.Invoke(0x00B6E944, 0x00B92F90, 0x60B);
                EnbEffectFactory.LogErrorMessage(0x60C, 0x00B936D4, System.Text.Encoding.Latin1.GetBytes(swatch));        // "Could not create swatch %s from file %s for PassEffect %d"
            }
            else
            {
                if (robj.GetClassId() == 0)
                {
                    var description = ((EnbMeshClass)robj).Model!.CurrentMaterial;
                    pass = Hold(pass, new EnbMaterialPassClass());
                    pass.SetTexture(description.Textures[0], 0);
                    pass.SetTexture(description.Textures[1], 1);
                    pass.SetShader(description.Shaders[0]);
                    if (!resetMappers && !projection0 && !projection1)
                    {
                        pass.SetMaterial(description.VertexMaterials[0]);
                        pass.Byte30 = false;
                    }
                    else
                    {
                        var source = description.VertexMaterials[0];
                        var material = new EnbVertexMaterialClass();
                        material.Assign(source!);
                        pass.SetMaterial(material);
                        material.ReleaseRef();
                        pass.Byte30 = false;
                    }
                }
                else
                {
                    EnbClientGameObject.ReportAssertionFailure?.Invoke(0x00B6E944, 0x00B92F90, 0x604);
                    EnbEffectFactory.LogErrorMessage(0x605, 0x00B9371C, System.Text.Encoding.Latin1.GetBytes(swatch));        // "Swatch %s for PassEffect %d is not a mesh!"
                }
                robj.ReleaseRef();
            }
        }
        if (pass is null)
        {
            pass = Hold(pass, new EnbMaterialPassClass());
            var texture = EnbW3DAssetManager.Instance!.GetTexture("missingtexture.tga", 0, 0, true);
            pass.SetTexture(texture, 0);
            texture!.ReleaseRef();
            pass.SetShader(EnbLandClass.PresetShaderC01140);
            var preset = EnbVertexMaterialPresets.Get(1);
            var material = preset;
            if (resetMappers || projection0 || projection1)
            {
                material = new EnbVertexMaterialClass();
                material.Assign(preset);
                preset.ReleaseRef();
            }
            pass.SetMaterial(material);
            material.ReleaseRef();
        }
        var effect = new EnbPassEffect(client, id, startTime, duration, cycleTime, pass, projection0, projection1);
        effect.Flags = hideBaseMesh ? effect.Flags | 0x200u : effect.Flags & 0xFFFFFDFFu;
        effect.Flags = resetMappers ? effect.Flags | 0x400u : effect.Flags & 0xFFFFFBFFu;
        if (projection0)
            effect.ReadProjection(ini, section, 0, "Projection0Axis"u8, "Projection0WorldScale"u8, "Projection0BoxScale"u8,
                "Projection0CylinderScale"u8, 0x800u, 0x1000u, 0x2000u, 0x4000u);
        if (projection1)
            effect.ReadProjection(ini, section, 1, "Projection1Axis"u8, "Projection1WorldScale"u8, "Projection1BoxScale"u8,
                "Projection1CylinderScale"u8, 0x8000u, 0x10000u, 0x20000u, 0x40000u);
        pass.ReleaseRef();
        return effect;
    }

    /// <summary>The stack pointer's assignment (006ECB70 into a temporary, then the inline copy): the new pass referenced,
    /// the held one released, the temporary released.</summary>
    private static EnbMaterialPassClass Hold(EnbMaterialPassClass? held, EnbMaterialPassClass made)
    {
        var temporary = made;
        made.AddRef();
        held?.ReleaseRef();
        temporary.ReleaseRef();
        return made;
    }

    private void ReadProjection(EnbIniClass ini, ReadOnlySpan<byte> section, uint stage, ReadOnlySpan<byte> axisKey,
        ReadOnlySpan<byte> worldKey, ReadOnlySpan<byte> boxKey, ReadOnlySpan<byte> cylinderKey, uint yBit, uint zBit,
        uint worldBit, uint boxBit)
    {
        int axis = ini.GetEnum(section, axisKey, 0, AxisNames);
        if (axis == 1)
        {
            Flags |= yBit;
            Flags &= ~zBit;
        }
        else
        {
            Flags &= ~yBit;
            if (axis == 2) Flags |= zBit;
            else Flags &= ~zBit;
        }
        var pair = Vector2.Zero;
        if (ini.FindEntry(section, worldKey) is not null)
        {
            Flags |= worldBit;
            pair.X = ini.GetFloat(section, worldKey, 1f);
        }
        else if (ini.FindEntry(section, boxKey) is not null)
        {
            Flags |= boxBit;
            var v = ini.GetVector2(section, boxKey, new Vector2(1f, 1f));
            pair.X = v.X == 0f || float.IsNaN(v.X) ? 0f : One / v.X;
            pair.Y = v.Y == 0f || float.IsNaN(v.Y) ? 0f : One / v.Y;
        }
        else
        {
            float f = ini.GetFloat(section, cylinderKey, 1f);
            pair.X = f == 0f || float.IsNaN(f) ? 0f : One / f;
        }
        SetStageScale(pair, stage);
    }
}
