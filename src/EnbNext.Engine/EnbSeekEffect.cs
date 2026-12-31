using System.Numerics;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The seek effects' matrix helper.</summary>
public static class EnbSeekMath
{
    /// <summary>0082ECB0(out, dir, pos) (cdecl), in the asm order: u = dir; (uy*uy + uz*uz) + ux*ux
    /// not 0.0f (equal or unordered skips) -&gt; u *= 00447C40 of it. a = 0.0 - uy, b = ux - 0.0, c = 0.0; (b*b + c*c) +
    /// a*a not 0 -&gt; k = 00447C40 of it, a *= k, b *= k, c = k * 0.0. The rows: (ux, a, c*uy - b*uz, pos.x), (uy, b, uz*a
    /// - c*ux, pos.y), (uz, c, b*ux - uy*a, pos.z): +X along the direction, +Y in the XY plane.</summary>
    public static EnbMatrix3D AlignXTo(float dx, float dy, float dz, float px, float py, float pz)
    {
        float ux = dx, uy = dy, uz = dz;
        float l = uy * uy + uz * uz + ux * ux;
        if (l != 0f && !float.IsNaN(l))
        {
            float k = EnbCollisionMath.InvSqrt(l);
            ux = ux * k;
            uy = uy * k;
            uz = uz * k;
        }
        float a = 0f - uy;
        float b = ux - 0f;
        float c = 0f;
        float l2 = b * b + c * c + a * a;
        if (l2 != 0f && !float.IsNaN(l2))
        {
            float k = EnbCollisionMath.InvSqrt(l2);
            a = a * k;
            b = b * k;
            c = k * 0f;
        }
        var m = EnbMatrix3D.Identity;
        m.M11 = ux; m.M12 = a; m.M13 = c * uy - b * uz; m.M14 = px;
        m.M21 = uy; m.M22 = b; m.M23 = uz * a - c * ux; m.M24 = py;
        m.M31 = uz; m.M32 = c; m.M33 = b * ux - uy * a; m.M34 = pz;
        return m;
    }
}

/// <summary>The seek effect base (vtable 00B003A0; constructor 006EF910 over the 00B00238 part, eff_seek.cpp 00B939E4): the
/// render object at +0xE0 placed from the source point toward the target point. Its slots: vt+8 006F06E0, vt+0xC
/// 006F0710, vt+0x18 006F0760; vt+0x1C 006E8890, vt+0x20 006EFC00, vt+0x3C 006EFC20 and the rest are 006E7D70's.</summary>
public class EnbSeekEffectBase : EnbRObjEffectObjectBase
{
    /// <summary>006EF910(client, id, start, duration, cycle, robj) (thiscall): the 00B00238 part (no flags), the
    /// vtable 00B003A0.</summary>
    protected EnbSeekEffectBase(IEnbGameObjectClient? client, uint id, uint startTime, uint duration, uint cycleTime,
        EnbRenderObjClass renderObject)
        : base(client, id, startTime, duration, cycleTime, renderObject)
    {
    }

    /// <summary>vt+8 006F06E0(out): RenderTransformGetTranslation 00941E60(+0xE0): Validate_Transform, then its
    /// translation.</summary>
    public Vector3 GetPosition()
    {
        RenderObject.ValidateTransform();
        ref readonly var t = ref RenderObject.Transform;
        return new Vector3(t.M14, t.M24, t.M34);
    }

    public override System.Numerics.Vector3 PlaceFor(System.Numerics.Vector3 p) => GetPosition();

    /// <summary>vt+0xC 006F0710(duration): -1 or 0 -&gt; ReportFailIfTriggered("duration != INFINITE_DURATION &amp;&amp; ..."
    /// 00B93A14, 00B939E4, 0x38) and 1; 006E6F10.</summary>
    public override void SetDuration(uint duration)
    {
        if (duration == 0xFFFFFFFFu || duration == 0)
        {
            EnbClientGameObject.ReportFailIfTriggered?.Invoke(0x00B93A14, 0x00B939E4, 0x38);
            duration = 1;
        }
        base.SetDuration(duration);
    }

    /// <summary>vt+0x18 006F0760 (fastcall): 006EFBB0; d = +0xB4 - +0xA8 per axis; +0xE0 vt+0x50 (Set_Transform)
    /// with 0082ECB0(d, +0xA8).</summary>
    protected internal override void Activate()
    {
        base.Activate();
        float dx = TargetX - SourceX;
        float dy = TargetY - SourceY;
        float dz = TargetZ - SourceZ;
        RenderObject.SetTransform(EnbSeekMath.AlignXTo(dx, dy, dz, SourceX, SourceY, SourceZ));
    }
}

/// <summary>The 0xE8 StraightSeekEffect (vtable 00B003EC; constructor 006F07F0 over 006EF910) effect class 4 (006EAFA0)
/// makes: +0xE4 1 / the duration. Its slots: vt+0 006F0930, vt+0xC 006F0980, vt+0x1C 006F0A00.</summary>
public sealed class EnbStraightSeekEffect : EnbSeekEffectBase
{
    /// <summary>+0xE4: 1.0 / the duration (+0x28).</summary>
    public float InverseDuration;

    /// <summary>006F07F0(client, id, start, duration, cycle, robj) (thiscall): d = 1 for -1 or 0, else the duration;
    /// 006EF910 with d; duration -1 -&gt; ReportAssertionFailure("duration != INFINITE_DURATION" 00B939C0, 00B939E4, 0x27);
    /// duration 0 -&gt; ReportAssertionFailure("duration != 0.0f" 00B939AC, 00B939E4, 0x28); the vtable 00B003EC; +0xE4 =
    /// 1.0 / +0x28 (unsigned); +0x7C = (+0x7C &amp; ~0x80) | 0x100.</summary>
    public EnbStraightSeekEffect(IEnbGameObjectClient? client, uint id, uint startTime, uint duration, uint cycleTime,
        EnbRenderObjClass renderObject)
        : base(client, id, startTime, duration == 0xFFFFFFFFu || duration == 0 ? 1u : duration, cycleTime, renderObject)
    {
        if (duration == 0xFFFFFFFFu)
            EnbClientGameObject.ReportAssertionFailure?.Invoke(0x00B939C0, 0x00B939E4, 0x27);
        if (duration == 0)
            EnbClientGameObject.ReportAssertionFailure?.Invoke(0x00B939AC, 0x00B939E4, 0x28);
        InverseDuration = Reciprocal(Duration);
        Flags = (Flags & 0xFFFFFF7Fu) | 0x100u;
    }

    /// <summary>1.0f / an unsigned (an exact FILD qword, one rounded FDIVR at 24 bits: EnbX87.DivByU32).</summary>
    private static float Reciprocal(uint v) => EnbX87.DivByU32(1f, v);

    /// <summary>vt+0xC 006F0980(duration): 006F0710's test, 006E6F10, then +0xE4 = 1.0 / +0x28.</summary>
    public override void SetDuration(uint duration)
    {
        base.SetDuration(duration);
        InverseDuration = Reciprocal(Duration);
    }

    /// <summary>vt+0x1C 006F0A00 (fastcall): 006E8890; f = (client +0x10BC - +0x24, an exact FILD of the unsigned) *
    /// +0xE4; d = +0xB4 - +0xA8 per axis; p = (dx*f + sx, dy*f + sy, f*dz + sz); +0xE0 vt+0x50 with 0082ECB0(d,
    /// p).</summary>
    protected internal override void Update()
    {
        base.Update();
        var client = Client!;
        uint elapsed = unchecked(client.Time10BC - StartTime);
        float f = EnbX87.MulU32(elapsed, InverseDuration);
        float dx = TargetX - SourceX;
        float dy = TargetY - SourceY;
        float dz = TargetZ - SourceZ;
        float x = dx * f;
        float y = dy * f;
        float px = x + SourceX;
        float py = y + SourceY;
        float pz = f * dz + SourceZ;
        RenderObject.SetTransform(EnbSeekMath.AlignXTo(dx, dy, dz, px, py, pz));
    }

    /// <summary>Effect class 4 006EAFA0(ini, section, id, start, duration, cycle, client, scale, hsv) (cdecl), in its
    /// order: BaseAssetID -&gt; CreateClientBaseAssetRenderObject 006F5140; none -&gt; ReportFailIfTriggered("!robj"
    /// 00B7200C, 00B92F90, 0x552) and null. UnaryNextLinkToRObj (00B93428), ResetMappers (00B93418) (009CB860, false);
    /// ResetMappers -&gt; RenderObjectMakeResourcesInstanceLocal 00496AE0(robj, 0). The 0xE8 effect 006F07F0; +0x7C bit 14
    /// / 15 set or cleared by the two; the creation reference released.</summary>
    public static EnbStraightSeekEffect? CreateFromDefinition(EnbIniClass ini, ReadOnlySpan<byte> section, uint id,
        uint startTime, uint duration, uint cycleTime, IEnbGameObjectClient? client, float scale, ReadOnlySpan<float> hsv)
    {
        int baseId = ini.GetInt(section, "BaseAssetID"u8, -1);
        var robj = EnbBaseAssetRenderObjectFactory.CreateClientBaseAssetRenderObject(baseId, client as IEnbBaseAssetClient, scale, hsv);
        if (robj is null)
        {
            EnbClientGameObject.ReportFailIfTriggered?.Invoke(0x00B7200C, 0x00B92F90, 0x552);
            return null;
        }
        bool unaryNext = ini.GetBool(section, "UnaryNextLinkToRObj"u8, false);
        bool resetMappers = ini.GetBool(section, "ResetMappers"u8, false);
        if (resetMappers)
            EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(robj, false);
        var effect = new EnbStraightSeekEffect(client, id, startTime, duration, cycleTime, robj);
        effect.Flags = unaryNext ? effect.Flags | 0x4000u : effect.Flags & 0xFFFFBFFFu;
        effect.Flags = resetMappers ? effect.Flags | 0x8000u : effect.Flags & 0xFFFF7FFFu;
        robj.ReleaseRef();
        return effect;
    }
}
