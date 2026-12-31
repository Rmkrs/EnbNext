using System.Numerics;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The 0xF0 ParticleJetEffect (vtable 00B00138; constructor 006ECC50 over the effect base 006E7D70; source
/// "Client\eff_p..." 00B938D4) effect class 12 (006EC950) makes: a particle emitter stretched from the source point to the
/// target point. Fields past the base: +0xE0 the emitter (Class_ID 0xF, a reference held), +0xE4 the emitter's particle
/// age in seconds, +0xE8 the minimum lifetime, +0xEC the forward velocity. +0x7C bit 14 Invert. Its slots: vt+0
/// 006ECEA0 (the destructor), vt+8 006ECFF0, vt+0x18 006ED130, vt+0x1C 006ED4F0, vt+0x20 006ED650; vt+4 006E7ED0, vt+0xC
/// 006E6F10, vt+0x10 006E5420, vt+0x14 006E5440, vt+0x24 006E8B60, vt+0x28 006E80D0, vt+0x2C 006E8170, vt+0x30 006E5460,
/// vt+0x34 006E81B0, vt+0x38 006E54A0, vt+0x3C 006E8DD0 are 006E7D70's.</summary>
public sealed class EnbParticleJetEffect : EnbEffectObjectBase
{
    private const uint SourceFile = 0x00B938D4;   // "Client\eff_p..."
    private const uint EmitterText = 0x00B938C8;  // "!Emitter"
    private static readonly float MinVelocity = BitConverter.UInt32BitsToSingle(0x3C23D70A);   // 00AE74FC 0.01f
    private static readonly float Third = BitConverter.UInt32BitsToSingle(0x3EAAAAAA);         // 00B00134
    private static readonly float Shorter = BitConverter.UInt32BitsToSingle(0x3F4CCCCD);       // 00AF8418 0.8f
    private static readonly float Longer = BitConverter.UInt32BitsToSingle(0x3F99999A);        // 00AEEC48 1.2f

    /// <summary>+0xE0: the emitter (null when the constructor got none).</summary>
    public EnbParticleEmitterClass? Emitter;
    protected override EnbRenderObjClass? Shown => Emitter;

    /// <summary>The destructor 006ECED0 (fastcall; vt+0 006ECEA0 over it), in its order: the vtable 00B00138; +0xE0
    /// released (+4 - 1, vt+0 at 0) and 0; the object part (the +0xCC chain, the +0x98 / +0x88 listeners);
    /// 006E6930.</summary>
    protected internal override void Destruct()
    {
        Emitter?.ReleaseRef();
        Emitter = null;
        DestructObjectPart();
        DestructBase();
    }

    /// <summary>+0xE4: FILD of the emitter buffer's maximum age (ms) times 0.001f (00AEDC40); 0 without an emitter.</summary>
    public float MaxAge;

    /// <summary>+0xE8: MinLifetime; one below 0.0f (or unordered) becomes +0xE4 times 00B00134.</summary>
    public float MinLifetime;

    /// <summary>+0xEC: the emitter's base velocity x times 1000.0f, at least 0.01f; 1.0f without an emitter.</summary>
    public float ForwardVelocity;

    /// <summary>006ECC50(client, id, start, duration, cycle, emitter, minLifetime) (thiscall, RET 0x1C), in its order:
    /// 006E7D70; +0xE4 = 0, +0xE8 = minLifetime, +0xEC = 1.0f, the vtable 00B00138, +0xE0 = emitter. None -&gt;
    /// ReportFailIfTriggered("!Emitter" 00B938C8, 00B938D4, 0x12) and the object as it is. Else its +4 + 1, its vt+0x50
    /// (Set_Transform) with the identity built on the stack; +0xE4 = FILD qword (the buffer's +0xB4, 0) * 0.001f, stored
    /// and kept; +0xE8 below 0.0f (FCOMP, TEST AH,0x1: unordered too) -&gt; that product * 00B00134; +0xEC = the emitter's
    /// +0xA0 * 1000.0f (00AE73B4), stored; below 0.01f (00AE74FC) or unordered -&gt; ReportFailIfTriggered("ForwardVelocity
    /// &lt; 0.01f" 00B938AC, 00B938D4, 0x25) and 0.01f; +0x7C |= 0x180.</summary>
    public EnbParticleJetEffect(IEnbGameObjectClient? client, uint id, uint startTime, uint duration, uint cycleTime,
        EnbParticleEmitterClass? emitter, float minLifetime)
        : base(client, id, startTime, duration, cycleTime)
    {
        MaxAge = 0f;
        MinLifetime = minLifetime;
        ForwardVelocity = 1f;
        Emitter = emitter;
        if (emitter is null)
        {
            EnbClientGameObject.ReportFailIfTriggered?.Invoke(EmitterText, SourceFile, 0x12);
            return;
        }
        emitter.AddRef();
        EnbMatrix3D identity = EnbMatrix3D.Identity;
        emitter.SetTransform(identity);
        float age = EnbX87.MulU32(emitter.Buffer!.MaxAge, 0.001f);
        MaxAge = age;
        if (!(MinLifetime >= 0f)) MinLifetime = age * Third;
        float velocity = emitter.BaseVel.X * 1000f;
        ForwardVelocity = velocity;
        if (!(velocity >= MinVelocity))
        {
            EnbClientGameObject.ReportFailIfTriggered?.Invoke(0x00B938AC, SourceFile, 0x25);
            ForwardVelocity = MinVelocity;
        }
        Flags |= 0x180;
    }

    /// <summary>vt+8 006ECFF0(out, p) (thiscall, RET 8): the stack LineSegClass from the source point to the target point, its
    /// first squared length (dz*dz + dx*dx) + dy*dy as 006E5720 has it, then 008DE5C0(out, p).</summary>
    public Vector3 FindClosestPoint(Vector3 p)
    {
        var seg = EnbLineEffectObject.MakeLineSeg(SourceX, SourceY, SourceZ, TargetX, TargetY, TargetZ, dxFirst: true);
        return EnbLineEffectObject.FindPointClosestTo(seg, p);
    }

    public override System.Numerics.Vector3 PlaceFor(System.Numerics.Vector3 p) => FindClosestPoint(p);

    /// <summary>vt+0x18 006ED130 (fastcall), in the asm order: 006E8800; no emitter -&gt;
    /// ReportFailIfTriggered("!Emitter", 00B938D4, 0x48) and return. 0097E2B0(emitter, (+0xEC, its +0xA4 * 1000.0f, its
    /// +0xA8 * 1000.0f)). t = FSQRT((dz*dz + dy*dy) + dx*dx) stored, / +0xEC stored (d = target - source); L = +0xE8 when
    /// t is below it or unordered (TEST AH,0x1), else +0xE4 when t is above it (TEST AH,0x41), else t. a = FILD(the
    /// buffer's +0xB4) * 0.001f stored. L * 0.8f (00AF8418) above a, or L * 1.2f (00AEEC48) not at least a (unordered
    /// too): the emitter's definition 0097EDE0, the emitter released, the definition's vt+0x1C (lifetime) = L, L = L / a
    /// stored; its six key sets (vt+0x5C..vt+0x70) and orientation random (vt+0x74, stored) read, each key time times L,
    /// written back (vt+0x78..vt+0x8C, the rotation with the orientation random), +0xE0 = 0097D910(definition), the
    /// definition deleted (vt+0(1)). Last the emitter's vt+0x34 (Add) with the scene +0x4C.</summary>
    protected internal override void Activate()
    {
        base.Activate();
        if (Emitter is not { } emitter)
        {
            EnbClientGameObject.ReportFailIfTriggered?.Invoke(EmitterText, SourceFile, 0x48);
            return;
        }
        float vy = emitter.BaseVel.Y * 1000f;
        float vz = emitter.BaseVel.Z * 1000f;
        emitter.SetBaseVelocity(new Vector3(ForwardVelocity, vy, vz));
        float dx = TargetX - SourceX;
        float dy = TargetY - SourceY;
        float dz = TargetZ - SourceZ;
        float length = MathF.Sqrt(dz * dz + dy * dy + dx * dx);
        float t = length / ForwardVelocity;
        float lifetime;
        if (!(t >= MinLifetime)) lifetime = MinLifetime;
        else if (t > MaxAge) lifetime = MaxAge;
        else lifetime = t;
        float age = EnbX87.MulU32(emitter.Buffer!.MaxAge, 0.001f);
        if (lifetime * Shorter > age || !(lifetime * Longer >= age))
        {
            var definition = emitter.ToDefinition();
            emitter.ReleaseRef();
            definition.SetLifetime(lifetime);
            float ratio = lifetime / age;
            var color = definition.GetColorKeyframes();
            var opacity = definition.GetOpacityKeyframes();
            var size = definition.GetSizeKeyframes();
            var rotation = definition.GetRotationKeyframes();
            var frame = definition.GetFrameKeyframes();
            var blurTime = definition.GetBlurTimeKeyframes();
            float orientationRandom = definition.GetOrientationRandom();
            ScaleKeyTimes(color.KeyTimes, color.NumKeyFrames, ratio);
            ScaleKeyTimes(opacity.KeyTimes, opacity.NumKeyFrames, ratio);
            ScaleKeyTimes(size.KeyTimes, size.NumKeyFrames, ratio);
            ScaleKeyTimes(rotation.KeyTimes, rotation.NumKeyFrames, ratio);
            ScaleKeyTimes(frame.KeyTimes, frame.NumKeyFrames, ratio);
            ScaleKeyTimes(blurTime.KeyTimes, blurTime.NumKeyFrames, ratio);
            definition.SetColorKeyframes(color);
            definition.SetOpacityKeyframes(opacity);
            definition.SetSizeKeyframes(size);
            definition.SetRotationKeyframes(rotation, orientationRandom);
            definition.SetFrameKeyframes(frame);
            definition.SetBlurTimeKeyframes(blurTime);
            Emitter = EnbParticleEmitterClass.CreateFromDefinition(definition);
        }
        Emitter!.AddToScene(Scene!);
    }

    /// <summary>The loops of 006ED130: key time i = L * key time i for i below the count (unsigned, JC).</summary>
    private static void ScaleKeyTimes(float[]? times, uint count, float ratio)
    {
        for (uint i = 0; i < count; i++)
            times![i] = ratio * times[i];
    }

    /// <summary>vt+0x1C 006ED4F0 (fastcall), in the asm order: 006E8890; no emitter -&gt;
    /// ReportFailIfTriggered("!Emitter", 00B938D4, 0x8C) and return. M = BuildTransformBetweenPoints 008C29B0 from the source
    /// point to the target point (+0x7C bit 14, Invert: from the target to the source), angle 0; the emitter's vt+0x50
    /// (Set_Transform)(M). s = FSQRT((dz*dz + dy*dy) + dx*dx) stored (d = target - source); 0097E2B0(emitter, (s / (FILD(the
    /// buffer's +0xB4) * 0.001f), its +0xA4 * 1000.0f, its +0xA8 * 1000.0f)).</summary>
    protected internal override void Update()
    {
        base.Update();
        if (Emitter is not { } emitter)
        {
            EnbClientGameObject.ReportFailIfTriggered?.Invoke(EmitterText, SourceFile, 0x8C);
            return;
        }
        var source = new Vector3(SourceX, SourceY, SourceZ);
        var target = new Vector3(TargetX, TargetY, TargetZ);
        EnbMatrix3D m = ((Flags >> 14) & 1) == 0
            ? EnbMatrix3D.BuildTransformBetweenPoints(source, target, 0f)
            : EnbMatrix3D.BuildTransformBetweenPoints(target, source, 0f);
        emitter.SetTransform(m);
        float dx = TargetX - SourceX;
        float dy = TargetY - SourceY;
        float dz = TargetZ - SourceZ;
        float s = MathF.Sqrt(dz * dz + dy * dy + dx * dx);
        float vy = emitter.BaseVel.Y * 1000f;
        float vz = emitter.BaseVel.Z * 1000f;
        float vx = s / EnbX87.MulU32(emitter.Buffer!.MaxAge, 0.001f);
        emitter.SetBaseVelocity(new Vector3(vx, vy, vz));
    }

    /// <summary>vt+0x20 006ED650 (fastcall): no emitter -&gt; ReportFailIfTriggered("!Emitter", 00B938D4, 0xA1); else its
    /// vt+0x38 (Remove).</summary>
    protected internal override void Deactivate()
    {
        if (Emitter is not { } emitter)
        {
            EnbClientGameObject.ReportFailIfTriggered?.Invoke(EmitterText, SourceFile, 0xA1);
            return;
        }
        emitter.RemoveFromScene();
    }

    /// <summary>Effect class 12 006EC950(ini, section, id, start, duration, cycle, client, scale, hsv) (cdecl), in its order:
    /// BaseAssetID -&gt; CreateClientBaseAssetRenderObject 006F5140; none -&gt; ReportFailIfTriggered("!robj" 00B7200C, 00B92F90,
    /// 0x69F) and null. Its vt+0xC (Class_ID) 0xF: Invert (00B938A4, 009CB860, false), MinLifetime (00B93894, 009CA770, -1.0),
    /// AllocateMemory(0xF0), 006ECC50; +0x7C bit 14 = Invert; the creation reference released. Another Class_ID:
    /// LogErrorMessage(line 0x6AC, "Base asset for particle jet effect %d isn't a particle emitter" 00B93848, EDI) and null.
    /// Retail leaves the render object there with nothing that points at it; here it is released.</summary> <remarks>The %d is
    /// EDI, the section's address in retail; the port's section is a span with no address and no stable per-object identity
    /// number, so 0 is printed there (as EnbPassEffect's log lines).</remarks>
    public static EnbParticleJetEffect? CreateFromDefinition(EnbIniClass ini, ReadOnlySpan<byte> section, uint id,
        uint startTime, uint duration, uint cycleTime, IEnbGameObjectClient? client, float scale, ReadOnlySpan<float> hsv)
    {
        int baseId = ini.GetInt(section, "BaseAssetID"u8, -1);
        var robj = EnbBaseAssetRenderObjectFactory.CreateClientBaseAssetRenderObject(baseId, client as IEnbBaseAssetClient, scale, hsv);
        if (robj is null)
        {
            EnbClientGameObject.ReportFailIfTriggered?.Invoke(0x00B7200C, 0x00B92F90, 0x69F);
            return null;
        }
        if (robj.GetClassId() != 0xF)
        {
            const uint SectionNumber = 0;
            EnbEffectFactory.LogErrorMessage(0x6AC, 0x00B93848, SectionNumber);        // "Base asset for particle jet effect %d isn't a particle emitter"
            robj.ReleaseRef();
            return null;
        }
        bool invert = ini.GetBool(section, "Invert"u8, false);
        float minLifetime = ini.GetFloat(section, "MinLifetime"u8, -1f);
        var effect = new EnbParticleJetEffect(client, id, startTime, duration, cycleTime, (EnbParticleEmitterClass)robj, minLifetime);
        effect.Flags = invert ? effect.Flags | 0x4000u : effect.Flags & 0xFFFFBFFFu;
        robj.ReleaseRef();
        return effect;
    }
}
