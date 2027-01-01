using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The +0x84 sub-object of the source-object effects (vtable 00AF0DDC: +0x88 / +0x8C its list links, +0x90 0):
/// the update listener RebindObjectUpdateListener 0073FDB0 links into the source object's list. The object's removal
/// reaches the effect's vt+4 (006E7690) with this sub-object.</summary>
public sealed class EnbEffectSourceListener(EnbEffectSourceObjectBase owner) : EnbObjectUpdateListener
{
    /// <summary>The effect whose +0x84 this listener is.</summary>
    public EnbEffectSourceObjectBase Owner { get; } = owner;

    /// <summary>The removal: the owner's vt+4 006E7690 with this listener.</summary>
    protected override void ObjectRemoved(EnbClientGameObject obj) => Owner.SourceRemoved(this);
}

/// <summary>The source-object effect base 006E7540 builds over 006E6710 (vtable 00B00060): +0x80 the source object,
/// +0x84 its update listener (vtable 00AF0DDC, +0x88 / +0x8C / +0x90 0), +0x94..+0xC0 the source transform (the
/// identity), +0xC4 the bone-name chain (EffectBoneNameChainCtor 00404ED5: empty). Its slots shared by the RObj /
/// Warp / Sound / Pass / Attach effects (vtables 00B001C0, 00B005F0, 00B000F0, 00B00184, 00AFFE88): vt+4 006E7690,
/// vt+0xC 006E6F10, vt+0x10 006E4880, vt+0x14 006E4860, vt+0x24 006E78A0, vt+0x28 006E7770, vt+0x2C 006E48A0;
/// 006E7850 / 006E7870 are the vt+0x18 / vt+0x1C those vtables give (or call first).</summary>
public class EnbEffectSourceObjectBase : EnbEffectBase
{
    /// <summary>+0x80: the source object (006E7770 finds it; 006E7690 clears it).</summary>
    public EnbClientGameObject? Source;
    protected override EnbClientGameObject? Whose => Source;
    /// <summary>+0x84: the update listener on the source.</summary>
    public readonly EnbEffectSourceListener SourceListener;
    /// <summary>+0x94..+0xC0: the source transform (006E7540: the identity; 006E7AA0 / 006E48A0 write it).</summary>
    public EnbMatrix3D SourceTransform = EnbMatrix3D.Identity;
    /// <summary>+0xC4: the bone-name chain (empty; 006E78A0 copies a parent's into it with 00843E80).</summary>
    public readonly EnbStdVector<string> BoneNameChain = new();

    /// <summary>006E7540(client, id, start, duration, cycle) (thiscall): 006E6710 with the same arguments, +0x80 = 0,
    /// +0x88 / +0x8C = 0, +0x84 = 00AF0DDC, +0x90 = 0, +0x94..+0xC0 the identity 3x4, the chain at +0xC4 (00404ED5), the
    /// vtable 00B00060. The field initialisers give the zeros and the identity.</summary>
    protected EnbEffectSourceObjectBase(IEnbGameObjectClient? client, uint id, uint startTime, uint duration, uint cycleTime)
        : base(client, id, startTime, duration, cycleTime)
    {
        SourceListener = new EnbEffectSourceListener(this);
    }

    /// <summary>The source-object destructor 006E4970 (fastcall; vt+0 of 00B00060 is 006E7660 over it; the SoundEffect's
    /// 006E93D0 and the RenderStateEffect's 006F02C0 are the same body), in its order: the +0xC4 chain destroyed
    /// (EffectBoneNameChainDtor 00418633 -> 00843DB0); the +0x84 listener (vtable 00AE7D54) unlinked; the base
    /// 006E6930.</summary>
    protected internal override void Destruct()
    {
        DestructSourcePart();
        base.Destruct();
    }

    /// <summary>006E6930 for a derived destructor that inlined the source-object part itself.</summary>
    protected void DestructBase() => base.Destruct();

    /// <summary>The part of 006E4970 every source-object destructor inlines before 006E6930.</summary>
    protected void DestructSourcePart()
    {
        BoneNameChain.Tidy();
        SourceListener.Listen(null);
    }

    /// <summary>vt+0x10 006E4880 (MOV EAX,ECX): the effect itself, so 006E9490 takes its TrackSource branch and
    /// 006E78A0 links unary effects to it.</summary>
    protected internal override EnbEffectSourceObjectBase? Slot10() => this;

    /// <summary>vt+0x14 006E4860 (XOR EAX,EAX).</summary>
    protected internal override EnbEffectBase? Slot14() => null;

    /// <summary>vt+4 006E7690(listener) (thiscall): only the +0x84 listener counts. +0x80 = 0; with +0x7C bit 8 the
    /// duration is set from the elapsed time (client +0x10BC - +0x24, unsigned: below 0x80000000 by the cycle rule of
    /// 006E6E30, else the cycle or 0), +0x7C |= 4, and the +0x5C / +0x60 trees marked (MarkEffectTreeForRemoval
    /// 006E6E30) in that order.</summary>
    public void SourceRemoved(EnbObjectUpdateListener listener)
    {
        if (!ReferenceEquals(listener, SourceListener)) return;
        Source = null;
        if (((Flags >> 8) & 1) == 0) return;
        var client = Client!;
        uint elapsed = unchecked(client.Time10BC - StartTime);
        if (elapsed < 0x80000000u)
        {
            uint cycle = CycleTime;
            if (cycle == 0 || elapsed == 0xFFFFFFFFu) Duration = elapsed;
            else if (elapsed == 0) Duration = cycle;
            else
            {
                uint whole = elapsed / cycle * cycle;
                Duration = whole;
                if (whole < elapsed) Duration = unchecked(whole + cycle);
            }
        }
        else if (CycleTime == 0) Duration = 0;
        else Duration = CycleTime;
        Flags |= 4;
        StartChild?.MarkTreeForRemoval();
        NextSibling?.MarkTreeForRemoval();
    }

    /// <summary>006E7850 (fastcall; thunk 0040E4E9): with a source (+0x80) 006E7AA0.</summary>
    protected internal override void Activate()
    {
        if (Source is not null) ReadSourceTransform();
    }

    /// <summary>006E7870 (fastcall; thunk 0040EAB6): with a source and +0x7C bit 7 (TrackSource) 006E7AA0.</summary>
    protected internal override void Update()
    {
        if (Source is not null && ((Flags >> 7) & 1) != 0) ReadSourceTransform();
    }

    /// <summary>006E7AA0 (fastcall): no source -&gt; ReportFailIfTriggered("SourceObject" 00B93044, 00B92F90, 0x234). An
    /// empty +0xC4 chain: +0x94..+0xC0 = the source's 00725AD0 (its source transform). A non-empty chain: +0x94..+0xC0 =
    /// the source's 006FED80 of the chain with "EMITTER" (00B93038) appended (retail's stack copy 00843B50 and push
    /// 00844680, read as an EnbBoneChainView).</summary>
    public void ReadSourceTransform()
    {
        if (Source is not { } source)
        {
            EnbClientGameObject.ReportFailIfTriggered?.Invoke(0x00B93044, 0x00B92F90, 0x234);
            return;
        }
        if (BoneNameChain.Count != 0)
        {
            SourceTransform = source.GetBoneChainTransform(new EnbBoneChainView(BoneNameChain, "EMITTER"));
            return;
        }
        SourceTransform = source.GetSourceTransform();
    }

    /// <summary>vt+0x28 006E7770(id) (thiscall, RET 4): +0x80 = FindClientObjectByObjectId(+0x20, id). Found:
    /// RebindObjectUpdateListener(+0x84) onto it, then 006E7AA0. Not found: LogErrorMessage(line 0x1E6,
    /// "Set_Source_Object_ID couldn't find the object!" 00B92FCC), +0x7C = (+0x7C &amp; ~1) | 2, vt+0x20, 006E7330 (the
    /// listener is left where it was).</summary>
    public virtual void SetSourceObjectId(uint id)
    {
        var client = Client!;
        Source = client.FindObject(id);
        if (Source is { } source)
        {
            SourceListener.Listen(source);
            ReadSourceTransform();
            return;
        }
        EnbEffectFactory.LogErrorMessage(0x1E6, 0x00B92FCC, 0);        // "Set_Source_Object_ID couldn't find the object!"
        Flags = (Flags & 0xFFFFFFFEu) | 2u;
        Deactivate();
        ReleaseSound();
    }

    /// <summary>vt+0x2C 006E48A0(transform) (thiscall, RET 4): +0x94..+0xC0 = the twelve floats.</summary>
    public void SetSourceTransform(in EnbMatrix3D transform) => SourceTransform = transform;

    /// <summary>vt+0x24 006E78A0(next) (thiscall, RET 4): the link l = +0x60 when next, else +0x5C; none -&gt; nothing.
    /// 006E74B0(l, +0x4C); l's +0x50 = +0x50 (reference added, the old released). With +0x7C bit 2 (marked): l's duration
    /// from its own elapsed time (client +0x10BC - +0x24: below 0x80000000 by the cycle rule, else 006E6F90(l, 0): the
    /// cycle, or 0 without one), l's +0x7C |= 4, its +0x5C / +0x60 trees marked. Then l's vt+0x10: none -&gt;
    /// ReportAssertionFailure("0" 00B6E944, 00B92F90, 0x229) and LogErrorMessage(line 0x22B, "Unary effect linked to
    /// non-unary effect %d" 00B93004, +0x54 or, for next, +0x58). Else no source: its vt+0x2C (+0x94); a non-empty chain:
    /// its +0xC4 = this chain (00843E80) and its vt+0x28(the source's +0x90); else its vt+0x28(the source's
    /// +0x90).</summary>
    public void LinkUnary(bool next)
    {
        var link = next ? NextSibling : StartChild;
        if (link is null) return;
        link.SetScene(Scene);
        link.SetCamera(Camera);
        if (((Flags >> 2) & 1) != 0)
        {
            var client = link.Client!;
            uint elapsed = unchecked(client.Time10BC - link.StartTime);
            if (elapsed < 0x80000000u)
            {
                uint cycle = link.CycleTime;
                if (cycle == 0 || elapsed == 0xFFFFFFFFu) link.Duration = elapsed;
                else if (elapsed == 0) link.Duration = cycle;
                else
                {
                    uint whole = elapsed / cycle * cycle;
                    link.Duration = whole;
                    if (whole < elapsed) link.Duration = unchecked(whole + cycle);
                }
            }
            else link.Duration = link.CycleTime == 0 ? 0u : link.CycleTime;
            link.Flags |= 4;
            link.StartChild?.MarkTreeForRemoval();
            link.NextSibling?.MarkTreeForRemoval();
        }
        var unary = link.Slot10();
        if (unary is null)
        {
            EnbClientGameObject.ReportAssertionFailure?.Invoke(0x00B6E944, 0x00B92F90, 0x229);
            EnbEffectFactory.LogErrorMessage(0x22B, 0x00B93004, unchecked((uint)(next ? Int58 : Int54)));        // "Unary effect linked to non-unary effect %d"
            return;
        }
        if (Source is not { } source)
        {
            unary.SetSourceTransform(SourceTransform);
            return;
        }
        if (BoneNameChain.Count != 0)
        {
            unary.BoneNameChain.Assign(BoneNameChain);
            unary.SetSourceObjectId(source.ObjectId);
            return;
        }
        unary.SetSourceObjectId(source.ObjectId);
    }
}

/// <summary>The 0xDC RObjEffect (vtable 00B001C0, eff_robj.cpp 00B93958; constructor 006EEEA0 over 006E7540) effect class 1
/// (006EA830) makes: +0xD8 its render object. +0x7C bit 9 ScaleToRadius, 10 InFrontOfObject, 11 FaceCamera, 12
/// ResetMappers.</summary>
public class EnbRObjEffect : EnbEffectSourceObjectBase
{
    /// <summary>+0xD8: the render object (a reference held).</summary>
    public EnbRenderObjClass? RenderObject { get; private set; }
    protected override EnbRenderObjClass? Shown => RenderObject;

    /// <summary>The destructor 006EF040 (fastcall; vt+0 006EF010, and the WarpEffect's 006F2640, call it), in its
    /// order: the vtable 00B001C0; +0xD8 released (+4 - 1, vt+0 at 0) and 0; the source-object part (the +0xC4 chain,
    /// the +0x84 listener); 006E6930.</summary>
    protected internal override void Destruct()
    {
        RenderObject?.ReleaseRef();
        RenderObject = null;
        DestructSourcePart();
        DestructBase();
    }

    /// <summary>006EEEA0(client, id, start, duration, cycle, robj) (thiscall), in its order: 006E7540, the vtable 00B001C0,
    /// +0xD8 = robj; none -&gt; ReportFailIfTriggered("!RObj" 00B72E5C, 00B93958, 0x28) and the object as it is. Else robj
    /// +4 + 1, robj vt+0x50 (Set_Transform) with the identity built on the stack, +0x7C |= 0x80.</summary>
    public EnbRObjEffect(IEnbGameObjectClient? client, uint id, uint startTime, uint duration, uint cycleTime,
        EnbRenderObjClass? renderObject)
        : base(client, id, startTime, duration, cycleTime)
    {
        RenderObject = renderObject;
        if (renderObject is null)
        {
            EnbClientGameObject.ReportFailIfTriggered?.Invoke(0x00B72E5C, 0x00B93958, 0x28);
            return;
        }
        renderObject.AddRef();
        EnbMatrix3D identity = EnbMatrix3D.Identity;
        renderObject.SetTransform(identity);
        Flags |= 0x80;
    }

    private EnbRenderObjClass Robj(string function) =>
        RenderObject!;

    /// <summary>vt+8 006EF120(out): the translation of the source transform (+0xA0, +0xB0, +0xC0).</summary>
    public System.Numerics.Vector3 GetPosition() => new(SourceTransform.M14, SourceTransform.M24, SourceTransform.M34);

    public override System.Numerics.Vector3 PlaceFor(System.Numerics.Vector3 p) => GetPosition();

    /// <summary>vt+0x18 006EF200 (fastcall): 006E7850; +0x7C bit 12 (ResetMappers) -&gt;
    /// RefreshRenderObjectMaterialsRecursive 00939750(+0xD8, 0); +0xD8 vt+0x34 (Add) with the scene +0x4C.</summary>
    protected internal override void Activate()
    {
        base.Activate();
        if (((Flags >> 12) & 1) != 0)
            EnbRenderObjectInstanceLocal.RefreshMaterialsRecursive(Robj("006EF200"), false);
        Robj("006EF200").AddToScene(Scene!);
    }

    /// <summary>vt+0x20 006EF4A0 (fastcall): +0xD8 vt+0x38 (Remove).</summary>
    protected internal override void Deactivate() => Robj("006EF4A0").RemoveFromScene();

    /// <summary>vt+0x1C 006EF250 (fastcall), in the asm order: 006E7870; no camera (+0x50) -&gt;
    /// ReportFailIfTriggered("!Camera" 00B92E20, 00B93958, 0x5E) and return. +0x7C bit 10 (InFrontOfObject) with a
    /// source: c = the camera's translation (00941E60: Validate_Transform, then +0x28 / +0x38 / +0x48), a = the source
    /// translation (+0xA0 / +0xB0 / +0xC0); d = c - a (each stored as float); l = (dz*dz + dy*dy) + dx*dx; l not 0.0f
    /// (FCOMP 00AE7244, TEST AH,0x40: equal or unordered skips) -&gt; d *= 00447C40(l); r = the source's vt+0x30; +0xA0 =
    /// dx*r + ax, +0xB0 = dy*r + ay, +0xC0 = r*dz + az. Bit 11 (FaceCamera): the camera's Validate_Transform (vt+0x4C),
    /// then the rotation columns rotated: +0x94/+0xA4/+0xB4 = its column 3, +0x98/+0xA8/+0xB8 = its column 1,
    /// +0x9C/+0xAC/+0xBC = its column 2. Last +0xD8 vt+0x50 (Set_Transform) with +0x94.</summary>
    protected internal override void Update()
    {
        base.Update();
        if (Camera is null)
        {
            EnbClientGameObject.ReportFailIfTriggered?.Invoke(0x00B92E20, 0x00B93958, 0x5E);
            return;
        }
        var camera = (EnbRenderObjClass)Camera!;
        if (((Flags >> 10) & 1) != 0 && Source is { } source)
        {
            camera.ValidateTransform();
            float cx = camera.Transform.M14, cy = camera.Transform.M24, cz = camera.Transform.M34;
            float ax = SourceTransform.M14, ay = SourceTransform.M24, az = SourceTransform.M34;
            float dx = cx - ax;
            float dy = cy - ay;
            float dz = cz - az;
            float l = dz * dz + dy * dy + dx * dx;
            if (l != 0f && !float.IsNaN(l))
            {
                float k = EnbCollisionMath.InvSqrt(l);
                dx = dx * k;
                dy = dy * k;
                dz = dz * k;
            }
            float r = source.GetDistanceRadius();
            float ox = dx * r;
            float oy = dy * r;
            SourceTransform.M14 = ox + ax;
            SourceTransform.M24 = oy + ay;
            SourceTransform.M34 = r * dz + az;
        }
        if (((Flags >> 11) & 1) != 0)
        {
            camera.ValidateTransform();
            ref readonly var c = ref camera.Transform;
            SourceTransform.M11 = c.M13;
            SourceTransform.M21 = c.M23;
            SourceTransform.M31 = c.M33;
            SourceTransform.M12 = c.M11;
            SourceTransform.M22 = c.M21;
            SourceTransform.M32 = c.M31;
            SourceTransform.M13 = c.M12;
            SourceTransform.M23 = c.M22;
            SourceTransform.M33 = c.M32;
        }
        Robj("006EF250").SetTransform(SourceTransform);
    }

    /// <summary>vt+0x28 006EF160(id) (thiscall, RET 4): +0x7C bit 9 (ScaleToRadius) with a source: +0xD8 vt+0x164
    /// (Scale) with 1.0f (00AE7240) / the source's vt+0x30 (FDIVR); 006E7770(id); again bit 9 with a source: Scale with
    /// the (new) source's vt+0x30.</summary>
    public override void SetSourceObjectId(uint id)
    {
        if (((Flags >> 9) & 1) != 0 && Source is { } before)
            Robj("006EF160").Scale(1f / before.GetDistanceRadius());
        base.SetSourceObjectId(id);
        if (((Flags >> 9) & 1) != 0 && Source is { } after)
            Robj("006EF160").Scale(after.GetDistanceRadius());
    }

    /// <summary>Effect class 1 006EA830(ini, section, id, start, duration, cycle, client, scale, hsv) (cdecl), in its
    /// order: BaseAssetID (ConfigGetInteger, -1) -&gt; CreateClientBaseAssetRenderObject 006F5140; none -&gt;
    /// ReportFailIfTriggered("!robj" 00B7200C, 00B92F90, 0x4F1) and null. ScaleToRadius (00B93468), InFrontOfObject
    /// (00B93498), FaceCamera (00B93488), ResetMappers (00B93418), each 009CB860 with false; ResetMappers -&gt;
    /// RenderObjectMakeResourcesInstanceLocal 00496AE0(robj, 0). The 0xDC effect 006EEEA0; +0x7C bits 9 / 10 / 11 / 12 set
    /// or cleared by the four in that order; the creation reference of robj released.</summary>
    public static EnbRObjEffect? CreateFromDefinition(EnbIniClass ini, ReadOnlySpan<byte> section, uint id,
        uint startTime, uint duration, uint cycleTime, IEnbGameObjectClient? client, float scale, ReadOnlySpan<float> hsv)
    {
        int baseId = ini.GetInt(section, "BaseAssetID"u8, -1);
        var robj = EnbBaseAssetRenderObjectFactory.CreateClientBaseAssetRenderObject(baseId, client as IEnbBaseAssetClient, scale, hsv);
        if (robj is null)
        {
            EnbClientGameObject.ReportFailIfTriggered?.Invoke(0x00B7200C, 0x00B92F90, 0x4F1);
            return null;
        }
        var flags = ReadRObjFlags(ini, section, robj);
        var effect = new EnbRObjEffect(client, id, startTime, duration, cycleTime, robj);
        effect.ApplyRObjFlags(flags);
        robj.ReleaseRef();
        return effect;
    }

    /// <summary>The four 009CB860 reads of 006EA830 / 006EAA40 and the ResetMappers 00496AE0 before the allocation.</summary>
    internal static (bool ScaleToRadius, bool InFront, bool FaceCamera, bool ResetMappers) ReadRObjFlags(EnbIniClass ini,
        ReadOnlySpan<byte> section, EnbRenderObjClass robj)
    {
        bool scaleToRadius = ini.GetBool(section, "ScaleToRadius"u8, false);
        bool inFront = ini.GetBool(section, "InFrontOfObject"u8, false);
        bool faceCamera = ini.GetBool(section, "FaceCamera"u8, false);
        bool resetMappers = ini.GetBool(section, "ResetMappers"u8, false);
        if (resetMappers)
            EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(robj, false);
        return (scaleToRadius, inFront, faceCamera, resetMappers);
    }

    internal void ApplyRObjFlags((bool ScaleToRadius, bool InFront, bool FaceCamera, bool ResetMappers) f)
    {
        Flags = f.ScaleToRadius ? Flags | 0x200u : Flags & 0xFFFFFDFFu;
        Flags = f.InFront ? Flags | 0x400u : Flags & 0xFFFFFBFFu;
        Flags = f.FaceCamera ? Flags | 0x800u : Flags & 0xFFFFF7FFu;
        Flags = f.ResetMappers ? Flags | 0x1000u : Flags & 0xFFFFEFFFu;
    }
}

/// <summary>The 0xE0 WarpEffect (vtable 00B005F0; constructor 006F25A0 over 006EEEA0) effect class 2 (006EAA40) makes:
/// +0xDC its fade.</summary>
public sealed class EnbWarpEffect : EnbRObjEffect
{
    private static readonly float FadeStep = BitConverter.UInt32BitsToSingle(0x3D4CCCCD);   // 00AE9AE4 0.05
    private static readonly float FadeGone = BitConverter.UInt32BitsToSingle(0x3DCCCCCD);   // 00AE74F8 0.1

    /// <summary>+0xDC: the fade (006F25A0: 0).</summary>
    public float Fade;

    // Not in the original client: the parts that the option "Hide warp tunnel" has hidden, each with a reference: the flash of the entry is over, and gone from the model, long before the warp is. Null: it hides nothing.
    private List<EnbRenderObjClass>? _hidden;

    /// <summary>006F25A0(client, id, start, duration, cycle, robj) (thiscall): 006EEEA0, the vtable 00B005F0, +0xDC = 0,
    /// RenderObjectMakeResourcesInstanceLocal 00496AE0(+0xD8, 0).</summary>
    public EnbWarpEffect(IEnbGameObjectClient? client, uint id, uint startTime, uint duration, uint cycleTime,
        EnbRenderObjClass? renderObject)
        : base(client, id, startTime, duration, cycleTime, renderObject)
    {
        Fade = 0f;
        EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(RenderObject, false);
    }

    protected internal override void Activate()
    {
        HideOrShow();
        base.Activate();
    }

    // Not in the original client: with the option on, the tunnel of the own ship and of the group's is not drawn. It runs on: its emitters emit, only their particles are hidden.
    private void HideOrShow()
    {
        bool hides = Client is EnbSClient { OwnOptions.Now.HideWarpTunnel: true } client && Source is { } source && client.IsOwnOrInGroup(source.ObjectId);
        if (hides == _hidden is not null) return;
        if (hides) Hide(RenderObject, _hidden = []);
        else
        {
            foreach (var part in _hidden!) part.SetHidden(false);
            LetGo();
        }
    }

    private void LetGo()
    {
        if (_hidden is not { } hidden) return;
        _hidden = null;
        foreach (var part in hidden) part.ReleaseRef();
    }

    protected internal override void Destruct()
    {
        LetGo();
        base.Destruct();
    }

    private static void Hide(EnbRenderObjClass? part, List<EnbRenderObjClass> hidden)
    {
        if (part is EnbParticleEmitterClass emitter) part = emitter.Buffer;
        if (part is null) return;
        int count = part.GetNumSubObjects();
        for (int i = 0; i < count; i++)
        {
            var sub = part.GetSubObject(i);
            Hide(sub, hidden);
            sub?.ReleaseRef();
        }

        if (count != 0 || part.IsHidden()) return;
        part.SetHidden(true);
        part.AddRef();
        hidden.Add(part);
    }

    /// <summary>vt+0x1C 006F2690 (fastcall), in the asm order: 006EF250. No source, or a source whose +0x90 is not negative
    /// and +0xF8 is not 2: x = +0xDC - 0.05f (00AE9AE4); x below 0.0f (ordered) -&gt; 0.0f; +0xDC = x; x below 0.1f
    /// (00AE74F8) or unordered -&gt; MarkEffectTreeForRemoval 006E6E30(this) and return. Then +0xDC not the bits of 1.0f:
    /// when it did not fade down, x = +0xDC + 0.05f, above 1.0f (00AE7240) or unordered -&gt; 1.0f, +0xDC = x;
    /// 00496110(+0xD8, +0xDC, +0xDC, +0xDC).</summary>
    protected internal override void Update()
    {
        base.Update();
        HideOrShow();
        var source = Source;
        bool down = false;
        if (source is null || ((int)source.ObjectId >= 0 && source.StateF8 != 2))
        {
            float x = Fade - FadeStep;
            if (0f > x) x = 0f;
            Fade = x;
            down = true;
            if (!(x >= FadeGone))
            {
                MarkTreeForRemoval();
                return;
            }
        }
        if (BitConverter.SingleToUInt32Bits(Fade) == 0x3F800000u) return;
        if (!down)
        {
            float x = Fade + FadeStep;
            if (!(x <= 1f)) x = 1f;
            Fade = x;
        }
        EnbEffectMaterials.SetEmissiveRecursive(RenderObject, Fade, Fade, Fade);
    }

    /// <summary>Effect class 2 006EAA40 (cdecl): 006EA830's steps with the line 0x50D and the 0xE0 effect
    /// 006F25A0.</summary>
    public static new EnbWarpEffect? CreateFromDefinition(EnbIniClass ini, ReadOnlySpan<byte> section, uint id,
        uint startTime, uint duration, uint cycleTime, IEnbGameObjectClient? client, float scale, ReadOnlySpan<float> hsv)
    {
        int baseId = ini.GetInt(section, "BaseAssetID"u8, -1);
        var robj = EnbBaseAssetRenderObjectFactory.CreateClientBaseAssetRenderObject(baseId, client as IEnbBaseAssetClient, scale, hsv);
        if (robj is null)
        {
            EnbClientGameObject.ReportFailIfTriggered?.Invoke(0x00B7200C, 0x00B92F90, 0x50D);
            return null;
        }
        var flags = ReadRObjFlags(ini, section, robj);
        var effect = new EnbWarpEffect(client, id, startTime, duration, cycleTime, robj);
        effect.ApplyRObjFlags(flags);
        robj.ReleaseRef();
        return effect;
    }
}

/// <summary>00496110(obj, r, g, b) and 00496240(obj, opacity) (cdecl): the emissive or the opacity set over a render object tree.</summary>
public static class EnbEffectMaterials
{
    /// <summary>00496240 (thunk 00412436): as <see cref="SetEmissiveRecursive"/> with 0092F010(opacity).</summary>
    public static bool SetOpacityRecursive(EnbRenderObjClass? obj, float opacity)
    {
        if (obj is null) return false;
        bool any = false;
        var info = obj.GetMaterialInfo();
        if (info.IsNull)
        {
            int count = obj.GetNumSubObjects();
            for (int i = 0; i < count; i++)
            {
                var sub = obj.GetSubObject(i);
                if (SetOpacityRecursive(sub, opacity)) any = true;
                sub?.ReleaseRef();
            }
            return any;
        }
        for (int i = 0; i < info.VertexMaterials.Count; i++)
        {
            var material = info.VertexMaterials[i];
            if (material is null) continue;
            material.AddRef();
            material.SetOpacity(opacity);
            material.ReleaseRef();
            any = true;
        }
        info.ReleaseRef();
        return any;
    }

    /// <summary>00496490(obj, half) (cdecl; by decompile): as <see cref="SetEmissiveRecursive"/>, each material with its own diffuse colour (0092EE20), or half of it.</summary>
    public static bool SetEmissiveFromDiffuse(EnbRenderObjClass? obj, bool half)
    {
        if (obj is null) return false;
        bool any = false;
        var info = obj.GetMaterialInfo();
        if (info.IsNull)
        {
            int count = obj.GetNumSubObjects();
            for (int i = 0; i < count; i++)
            {
                var sub = obj.GetSubObject(i);
                if (SetEmissiveFromDiffuse(sub, half)) any = true;
                sub?.ReleaseRef();
            }
            return any;
        }
        for (int i = 0; i < info.VertexMaterials.Count; i++)
        {
            var material = info.VertexMaterials[i];
            if (material is null) continue;
            var colour = material.GetDiffuse();
            material.SetEmissive(half ? colour * 0.5f : colour);
            any = true;
        }
        info.ReleaseRef();
        return any;
    }

    /// <summary>00496110: null -&gt; false. The material info (vt+0x148; of the ported classes only MeshClass's 0093ED80
    /// gives one): none -&gt; each sub-object (vt+0x60 count, vt+0x64(i)) walked the same way, any true making the result
    /// true, each released. Else each vertex material (+0xC array, +0x18 count), referenced, gets 0092EFA0(r, g, b)
    /// (SetEmissive) and is released, the result true; the info released.</summary>
    public static bool SetEmissiveRecursive(EnbRenderObjClass? obj, float r, float g, float b)
    {
        if (obj is null) return false;
        bool any = false;
        var info = obj is EnbMeshClass mesh ? mesh.GetMaterialInfo() : default;
        if (info.IsNull)
        {
            int count = obj.GetNumSubObjects();
            for (int i = 0; i < count; i++)
            {
                var sub = obj.GetSubObject(i);
                bool set = SetEmissiveRecursive(sub, r, g, b);
                if (any || set) any = true;
                sub?.ReleaseRef();
            }
            return any;
        }
        int n = info.VertexMaterials.Count;
        for (int i = 0; i < n; i++)
        {
            var material = info.VertexMaterials[i];
            if (material is null) continue;
            material.AddRef();
            material.SetEmissive(new System.Numerics.Vector3(r, g, b));
            material.ReleaseRef();
            any = true;
        }
        info.ReleaseRef();
        return any;
    }
}
