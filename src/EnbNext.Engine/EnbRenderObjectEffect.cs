using System.Numerics;
using EnbNext.Assets;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The sub-objects at effect +0x88 (the source) and +0x98 (the target) (vtable 00AF0DDC, +4 / +8 / +0xC their
/// list links): the update listeners RebindObjectUpdateListener 0073FDB0 links into the object's list. The object's
/// removal reaches the effect's vt+4 (006E7ED0) with the sub-object.</summary>
public sealed class EnbEffectObjectListener(EnbEffectObjectBase owner) : EnbObjectUpdateListener
{
    /// <summary>The effect whose +0x88 or +0x98 this listener is.</summary>
    public EnbEffectObjectBase Owner { get; } = owner;

    /// <summary>The removal: the owner's vt+4 006E7ED0 with this listener.</summary>
    protected override void ObjectRemoved(EnbClientGameObject obj) => Owner.ObjectRemoved(this);
}

/// <summary>The effect base 006E7D70 builds over 006E6710 (vtable 00B0009C): +0x80 the source object, +0x84 the
/// target object, +0x88 / +0x98 their listeners (vtable 00AF0DDC), +0xA8..+0xB0 the source point, +0xB4..+0xBC the
/// target point, +0xC0..+0xC8 the target offset (all 0), +0xCC the bone-name chain (EffectBoneNameChainCtor 00404ED5
/// -> 00843910: empty). Its slots (vtable 00B0009C; / d / e): vt+4 006E7ED0, vt+0x10 006E5420 (0), vt+0x14 006E5440
/// (the effect), vt+0x18 006E8800, vt+0x1C 006E8890, vt+0x28 006E80D0, vt+0x30 006E5460, vt+0x34 006E81B0, vt+0x38
/// 006E54A0. vt+0x24 006E8B60, vt+0x2C 006E8170 and vt+0x3C 006E8DD0.</summary>
public class EnbEffectObjectBase : EnbEffectBase
{
    /// <summary>vt+0x14 = 006E5440 (MOV EAX,ECX): the effect itself.</summary>
    protected internal override EnbEffectBase? Slot14() => this;

    /// <summary>+0x80: the source object (006E80D0 finds it; 006E7ED0 clears it).</summary>
    public EnbClientGameObject? SourceObject;
    protected override EnbClientGameObject? Whose => SourceObject;
    /// <summary>+0x84: the target object (006E81B0 finds it; 006E7ED0 clears it).</summary>
    public EnbClientGameObject? TargetObject;
    /// <summary>+0x88: the source's update listener.</summary>
    public readonly EnbEffectObjectListener SourceListener;
    /// <summary>+0x98: the target's update listener.</summary>
    public readonly EnbEffectObjectListener TargetListener;
    /// <summary>+0xA8, +0xAC, +0xB0: the source point.</summary>
    public float SourceX, SourceY, SourceZ;
    /// <summary>+0xB4, +0xB8, +0xBC: the target point.</summary>
    public float TargetX, TargetY, TargetZ;
    /// <summary>+0xC0, +0xC4, +0xC8: the offset added to the target object's position.</summary>
    public float OffsetX, OffsetY, OffsetZ;
    /// <summary>+0xCC: the bone-name chain (empty).</summary>
    public readonly EnbStdVector<string> BoneNameChain = new();

    /// <summary>The object-base destructor 006E5510 (fastcall; vt+0 of 00B0009C is 006E7EA0 over it), in its order: the
    /// +0xCC chain destroyed (00418633); the +0x98 listener (vtable 00AE7D54) unlinked, then the +0x88 one; the base
    /// 006E6930.</summary>
    protected internal override void Destruct()
    {
        DestructObjectPart();
        base.Destruct();
    }

    /// <summary>The part of 006E5510 every object-base destructor inlines before 006E6930.</summary>
    protected void DestructObjectPart()
    {
        BoneNameChain.Tidy();
        TargetListener.Listen(null);
        SourceListener.Listen(null);
    }

    /// <summary>006E6930 for a derived destructor that inlined the object part itself.</summary>
    protected void DestructBase() => base.Destruct();

    /// <summary>006E7D70(client, id, start, duration, cycle) (thiscall): 006E6710 with the same arguments, then +0x80 /
    /// +0x84 = 0, the two 00AF0DDC sub-objects with their words 0, +0xA8..+0xC8 = 0, the chain at +0xCC, the vtable
    /// 00B0009C. The field initialisers give the zeros.</summary>
    protected EnbEffectObjectBase(IEnbGameObjectClient? client, uint id, uint startTime, uint duration, uint cycleTime)
        : base(client, id, startTime, duration, cycleTime)
    {
        SourceListener = new EnbEffectObjectListener(this);
        TargetListener = new EnbEffectObjectListener(this);
    }

    /// <summary>The marked-duration rule 006E7ED0 inlines: elapsed = client +0x10BC - +0x24 (unsigned); below 0x80000000:
    /// no cycle or 0xFFFFFFFF -> elapsed, 0 -> the cycle, else elapsed rounded up to whole cycles; else the cycle or 0.</summary>
    private void SetDurationFromElapsed(string function)
    {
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
    }

    /// <summary>vt+4 006E7ED0(listener) (thiscall): the +0x88 listener: +0x80 = 0; with +0x7C bit 9 the duration from the
    /// elapsed time, 006E8090(4, 1) (+0x7C |= 4), the +0x5C / +0x60 trees marked. The +0x98 listener: +0x84 = 0; with bit
    /// 10 the same with +0x7C |= 4 inline. Any other listener: nothing.</summary>
    public void ObjectRemoved(EnbObjectUpdateListener listener)
    {
        if (ReferenceEquals(listener, SourceListener))
        {
            SourceObject = null;
            if (((Flags >> 9) & 1) == 0) return;
        }
        else if (ReferenceEquals(listener, TargetListener))
        {
            TargetObject = null;
            if (((Flags >> 10) & 1) == 0) return;
        }
        else return;
        SetDurationFromElapsed("006E7ED0");
        Flags |= 4;
        StartChild?.MarkTreeForRemoval();
        NextSibling?.MarkTreeForRemoval();
    }

    /// <summary>The target point from the target object (006E8800 / 006E8890 / 006E81B0): p = its vt+0x24; +0xB8 =
    /// p.y + +0xC4, +0xB4 = p.x + +0xC0, +0xBC = p.z + +0xC8.</summary>
    private void ReadTargetPoint(EnbClientGameObject target)
    {
        var p = target.GetPosition();
        float x = p.X + OffsetX;
        float y = p.Y + OffsetY;
        float z = p.Z + OffsetZ;
        TargetY = y;
        TargetX = x;
        TargetZ = z;
    }

    /// <summary>vt+0x18 006E8800 (fastcall): a source -> 006E8F80; a target -> its point plus the offset (<see
    /// cref="ReadTargetPoint"/>).</summary>
    protected internal override void Activate()
    {
        if (SourceObject is not null) ReadSourcePoint();
        if (TargetObject is { } target) ReadTargetPoint(target);
    }

    /// <summary>vt+0x1C 006E8890 (fastcall), in the asm order: a source with +0x7C bit 7 -> 006E8F80; a target with bit
    /// 8 -> its point plus the offset. Bit 13 with a target: r = its vt+0x30, c = its vt+0x24; the stack LineSegClass
    /// from the source point to the target point (<see cref="EnbLineEffectObject.MakeLineSeg"/>), the cast result
    /// (fraction 1.0, the rest 0); 008C9370(seg, sphere (c, r), result) true -> +0xB4 = dx*f + sx, +0xB8 = sy + dy*f,
    /// +0xBC = sz + dz*f (d the segment's delta, f the fraction).</summary>
    protected internal override void Update()
    {
        if (SourceObject is not null && ((Flags >> 7) & 1) != 0) ReadSourcePoint();
        if (TargetObject is { } target && ((Flags >> 8) & 1) != 0) ReadTargetPoint(target);
        if (((Flags >> 13) & 1) == 0 || TargetObject is not { } t) return;
        float r = t.GetDistanceRadius();
        var c = t.GetPosition();
        var seg = EnbLineEffectObject.MakeLineSeg(SourceX, SourceY, SourceZ, TargetX, TargetY, TargetZ);
        var sphere = new EnbSphereClass { Center = c, Radius = r };
        var result = new EnbCastResultStruct { Fraction = 1f };
        if (!EnbCollisionMath.CastLineSphere(seg, sphere, ref result)) return;
        float f = result.Fraction;
        float y = seg.Delta.Y * f;
        float z = seg.Delta.Z * f;
        TargetX = seg.Delta.X * f + seg.P0.X;
        TargetY = seg.P0.Y + y;
        TargetZ = seg.P0.Z + z;
    }


    /// <summary>006E8F80 (fastcall): no source -&gt; ReportFailIfTriggered("!SourceObject" 00B93044, 00B92F90, 0x354). An
    /// empty +0xCC chain: +0xA8..+0xB0 = the source's vt+0x24. A non-empty chain: m = the source's 006FED80 of the chain
    /// with "EMITTER" (00B93038) appended (retail's stack copy 00843B50 and push 00844680, read as an EnbBoneChainView);
    /// +0xAC = m[7], +0xA8 = m[3], +0xB0 = m[0xB] (its translation).</summary>
    public void ReadSourcePoint()
    {
        if (SourceObject is not { } source)
        {
            EnbClientGameObject.ReportFailIfTriggered?.Invoke(0x00B93044, 0x00B92F90, 0x354);
            return;
        }
        if (BoneNameChain.Count != 0)
        {
            var m = source.GetBoneChainTransform(new EnbBoneChainView(BoneNameChain, "EMITTER"));
            SourceY = m.M24;
            SourceX = m.M14;
            SourceZ = m.M34;
            return;
        }
        var p = source.GetPosition();
        SourceX = p.X;
        SourceY = p.Y;
        SourceZ = p.Z;
    }

    /// <summary>vt+0x28 006E80D0(id) (thiscall, RET 4): +0x80 = FindClientObjectByObjectId(+0x20, id). Found:
    /// RebindObjectUpdateListener(+0x88) onto it, then 006E8F80. Not found: LogErrorMessage(line 0x27C,
    /// "Set_Source_Object_ID couldn't find the object!" 00B92FCC), +0x7C = (+0x7C &amp; ~1) | 2, vt+0x20, 006E7330.</summary>
    public virtual void SetSourceObjectId(uint id)
    {
        var client = Client!;
        SourceObject = client.FindObject(id);
        if (SourceObject is { } source)
        {
            SourceListener.Listen(source);
            ReadSourcePoint();
            return;
        }
        EnbEffectFactory.LogErrorMessage(0x27C, 0x00B92FCC, 0);        // "Set_Source_Object_ID couldn't find the object!"
        Flags = (Flags & 0xFFFFFFFEu) | 2u;
        Deactivate();
        ReleaseSound();
    }

    /// <summary>vt+0x34 006E81B0(id) (thiscall, RET 4): +0x84 = FindClientObjectByObjectId(+0x20, id) and
    /// RebindObjectUpdateListener(+0x98) onto it (found or not). Found: the target point from it plus the offset. Not
    /// found: LogErrorMessage(line 0x297, "Set_Target_Object_ID couldn't find the object!" 00B93054), +0x7C = (+0x7C
    /// &amp; ~1) | 2, vt+0x20, 006E7330.</summary>
    public virtual void SetTargetObjectId(uint id)
    {
        var client = Client!;
        TargetObject = client.FindObject(id);
        TargetListener.Listen(TargetObject);
        if (TargetObject is { } target)
        {
            ReadTargetPoint(target);
            return;
        }
        EnbEffectFactory.LogErrorMessage(0x297, 0x00B93054, 0);        // "Set_Target_Object_ID couldn't find the object!"
        Flags = (Flags & 0xFFFFFFFEu) | 2u;
        Deactivate();
        ReleaseSound();
    }

    /// <summary>vt+0x24 006E8B60(next) (thiscall, RET 4): the link l = +0x60 when next, else +0x5C; none -&gt; nothing.
    /// 006E74B0(l, +0x4C); l's +0x50 = +0x50 (reference added, the old released). With +0x7C bit 2: l's duration from its
    /// own elapsed time (below 0x80000000 by the cycle rule, else 006E6F90(l, 0)), 006E8090(l, 4, 1), its +0x5C / +0x60
    /// trees marked. Then l's vt+0x14 (a binary effect): no source -&gt; its vt+0x30(+0xA8), a non-empty chain -&gt; its
    /// vt+0x2C(the source's +0x90, +0xCC), else its vt+0x28(the source's +0x90); no target -&gt; its vt+0x38(+0xB4), else
    /// its vt+0x34(the target's +0x90); its +0xC0..+0xC8 = the offset. Else l's vt+0x10 (a unary effect): set -&gt; this
    /// vt+0x3C(it, next); none -&gt; ReportAssertionFailure("0" 00B6E944, 00B92F90, 0x32F) and LogErrorMessage(line 0x331,
    /// "Invalid effect %d (neither unary nor binary!)" 00B9308C, +0x54 or, for next, +0x58).</summary>
    public void LinkTo(bool next)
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
        if (link.Slot14() is { } b)
        {
            var binary = (EnbEffectObjectBase)b!;
            if (SourceObject is not { } source) binary.SetSourcePoint(new Vector3(SourceX, SourceY, SourceZ));
            else if (BoneNameChain.Count != 0) binary.SetSourceObjectIdWithChain(source.ObjectId, BoneNameChain);
            else binary.SetSourceObjectId(source.ObjectId);
            if (TargetObject is not { } target) binary.SetTargetPoint(new Vector3(TargetX, TargetY, TargetZ));
            else binary.SetTargetObjectId(target.ObjectId);
            binary.OffsetX = OffsetX;
            binary.OffsetY = OffsetY;
            binary.OffsetZ = OffsetZ;
            return;
        }
        if (link.Slot10() is { } unary)
        {
            LinkUnaryEffect(unary, next);
            return;
        }
        EnbClientGameObject.ReportAssertionFailure?.Invoke(0x00B6E944, 0x00B92F90, 0x32F);
        EnbEffectFactory.LogErrorMessage(0x331, 0x00B9308C, unchecked((uint)(next ? Int58 : Int54)));        // "Invalid effect %d (neither unary nor binary!)"
    }

    /// <summary>vt+0x2C 006E8170(id, chain) (thiscall, RET 8): 00843E80(+0xCC, chain), then vt+0x28(id).</summary>
    public void SetSourceObjectIdWithChain(uint id, EnbStdVector<string> chain)
    {
        BoneNameChain.Assign(chain);
        SetSourceObjectId(id);
    }

    /// <summary>The same with the chain of a packet, which lies on the retail heap.</summary>
    internal unsafe void SetSourceObjectIdWithChain(uint id, EnbBoneNameChain* chain)
    {
        BoneNameChain.Erase(0, BoneNameChain.Count);
        for (var name = chain->Names.First; name != chain->Names.Last; name++) BoneNameChain.PushBack(name->ToString());
        SetSourceObjectId(id);
    }

    /// <summary>ApplyBinaryEffectSpatialOffsets 006E82A0 (x87 at 24-bit precision): the offset +0xC0 from the target object to the point the effect
    /// goes to. Without a distance it is the packet's, turned with the target. With one it stands off the way there at a right angle, turned round it
    /// by the angle in degrees: below 0 that far, else the distance in parts of 200 of the way and 0.67 of the target's radius; and the way is made
    /// longer by a quarter, so that the effect passes the target. Without a target nothing happens.</summary>
    public void SetTargetPlace(short angle, short distance, Vector3 offset)
    {
        if (TargetObject is not { } target) return;
        if (distance == 0)
        {
            var turn = target.GetSourceTransform().OrthonormalInverse();       // 00725AD0, 008C2BC0
            OffsetX = offset.X * turn.M11 + offset.Z * turn.M31 + offset.Y * turn.M21;
            OffsetY = offset.X * turn.M12 + offset.Z * turn.M32 + offset.Y * turn.M22;
            OffsetZ = offset.X * turn.M13 + offset.Z * turn.M33 + offset.Y * turn.M23;
            return;
        }
        var from = SourceObject is { } source ? source.GetPosition() : new Vector3(SourceX, SourceY, SourceZ);
        var at = target.GetPosition();
        float wayX = at.X - from.X, wayY = at.Y - from.Y, wayZ = at.Z - from.Z;
        float squared = wayX * wayX + wayZ * wayZ + wayY * wayY;
        float part = MathF.Sqrt(squared) * 0.005f;              // 00B000EC
        float x = wayX, y = wayY, z = wayZ;
        if (squared != 0f && !float.IsNaN(squared))
        {
            float k = EnbCollisionMath.InvSqrt(squared);
            x = k * wayX;
            y = wayY * k;
            z = wayZ * k;
        }
        // The first axis across the way lies level, the second is at a right angle to both.
        float sideX = 0f - y, sideY = x - 0f;
        const float sideZ = 0f;
        float upX = sideZ * y - sideY * z, upY = z * sideX - sideZ * x, upZ = sideY * x - y * sideX;
        float radians = (float)(angle * 0.017453293005625408);  // the double 00AFBDD0
        float sin = (float)Math.Sin(radians), cos = (float)Math.Cos(radians);
        float acrossX = upX * cos - sideX * sin, acrossY = upY * cos - sideY * sin, acrossZ = upZ * cos - sideZ * sin;
        float far = distance < 0 ? -(int)distance : target.GetDistanceRadius() * 0.67f + distance * part;       // 00AFD370
        acrossX = far * acrossX;
        acrossY = far * acrossY;
        acrossZ = far * acrossZ;
        float pastX = (wayX + acrossX) * 1.25f, pastY = (wayY + acrossY) * 1.25f, pastZ = (wayZ + acrossZ) * 1.25f;     // 00B000E8
        pastX += from.X;
        pastY += from.Y;
        pastZ += from.Z;
        OffsetX = pastX - at.X;
        OffsetY = pastY - at.Y;
        OffsetZ = pastZ - at.Z;
    }

    /// <summary>vt+0x3C 006E8DD0(unary, next) (thiscall, RET 8): +0x7C bit 12 (next) or bit 11 (UnaryNextLinkToTarget /
    /// UnaryStartLinkToTarget) clear: a source -&gt; (a non-empty chain: id = its +0x90, the unary's +0xC4 = this chain
    /// (00843E80)) the unary's vt+0x28(the source's +0x90); no source -&gt; d = +0xB4 - +0xA8 per axis, the unary's
    /// vt+0x2C(0082ECB0(d, +0xA8)). Set: a target -&gt; the unary's vt+0x28(its +0x90); else d = +0xA8 - +0xB4, the unary's
    /// vt+0x2C(0082ECB0(d, +0xB4)).</summary>
    protected internal virtual void LinkUnaryEffect(EnbEffectSourceObjectBase unary, bool next)
    {
        uint mask = next ? 0x1000u : 0x800u;
        if ((Flags & mask) == 0)
        {
            if (SourceObject is { } source)
            {
                uint sid = source.ObjectId;
                if (BoneNameChain.Count != 0) unary.BoneNameChain.Assign(BoneNameChain);
                unary.SetSourceObjectId(sid);
                return;
            }
            float dx = TargetX - SourceX;
            float dy = TargetY - SourceY;
            float dz = TargetZ - SourceZ;
            unary.SetSourceTransform(EnbSeekMath.AlignXTo(dx, dy, dz, SourceX, SourceY, SourceZ));
            return;
        }
        if (TargetObject is { } target)
        {
            unary.SetSourceObjectId(target.ObjectId);
            return;
        }
        float ex = SourceX - TargetX;
        float ey = SourceY - TargetY;
        float ez = SourceZ - TargetZ;
        unary.SetSourceTransform(EnbSeekMath.AlignXTo(ex, ey, ez, TargetX, TargetY, TargetZ));
    }

    /// <summary>vt+0x30 006E5460(point): +0xA8..+0xB0.</summary>
    public void SetSourcePoint(Vector3 point)
    {
        SourceX = point.X;
        SourceY = point.Y;
        SourceZ = point.Z;
    }

    /// <summary>vt+0x38 006E54A0(point): +0xB4..+0xBC.</summary>
    public void SetTargetPoint(Vector3 point)
    {
        TargetX = point.X;
        TargetY = point.Y;
        TargetZ = point.Z;
    }
}

/// <summary>The render-object part of the 006E7D70 effects (vtable 00B00238): +0xE0 the render object. Its slots shared by
/// the render-object effect (00B00284) and the seek effects (00B003A0 and the classes over it): vt+0x18 006EFBB0, vt+0x20
/// 006EFC00, vt+0x3C 006EFC20.</summary>
public class EnbRObjEffectObjectBase : EnbEffectObjectBase
{
    /// <summary>+0xE0: the render object (a reference held; 0 after the destructor).</summary>
    public EnbRenderObjClass RenderObject { get; private set; }
    protected override EnbRenderObjClass? Shown => RenderObject;

    /// <summary>The 00B00238 destructor 006EFA70 (fastcall; 006EFDE0 is the same body), the one of the render-object effect (vt+0 006EFDB0
    /// over 006EFDE0), the 00B00238 part (006EFA40) and the seek effects (the seek base 006F0690, StraightSeek 006F0930, SpiralSeek 006F0C70;
    /// SplineRandomSeek 006F1250 and LinearRandomSeek 006F19C0 end with it), in its order: the vtable 00B00238; +0xE0 vt+0x3C (Get_Scene, not
    /// tested for null: a null render object faults) not null -&gt; ReportAssertionFailure("RObj-&gt;Get_Scene == NULL" 00B93988, 00B93958,
    /// 0xD0) (the reference Get_Scene added stays in retail; it is released here); +0xE0 released (+4 - 1, vt+0 at 0) and 0; the object part
    /// (the +0xCC chain, the +0x98 / +0x88 listeners); 006E6930.</summary>
    protected internal override void Destruct()
    {
        if (RenderObject.GetScene() is { } scene)
        {
            scene.ReleaseRef();
            EnbClientGameObject.ReportAssertionFailure?.Invoke(0x00B93988, 0x00B93958, 0xD0);
        }
        RenderObject?.ReleaseRef();
        RenderObject = null!;
        DestructObjectPart();
        DestructBase();
    }

    /// <summary>The 00B00238 part of 006EFC70 / 006EF910 (thiscall), in its order: 006E7D70 with the first five, the
    /// vtable 00B00238, +0xE0 = robj and its +4 + 1 (no test: a null robj faults), robj vt+0x50 (Set_Transform) with the
    /// identity built on the stack.</summary>
    protected EnbRObjEffectObjectBase(IEnbGameObjectClient? client, uint id, uint startTime, uint duration, uint cycleTime,
        EnbRenderObjClass renderObject)
        : base(client, id, startTime, duration, cycleTime)
    {
        RenderObject = renderObject;
        renderObject.AddRef();
        EnbMatrix3D identity = EnbMatrix3D.Identity;
        renderObject.SetTransform(identity);
    }

    /// <summary>vt+0x18 006EFBB0 (fastcall; thunk 00405F01): 006E8800, then with +0x7C bit 15 (ResetMappers)
    /// RefreshRenderObjectMaterialsRecursive 00939750(+0xE0, 0), then +0xE0 vt+0x34 (Add) with the scene
    /// +0x4C.</summary>
    protected internal override void Activate()
    {
        base.Activate();
        if (((Flags >> 15) & 1) != 0)
            EnbRenderObjectInstanceLocal.RefreshMaterialsRecursive(RenderObject, false);
        RenderObject.AddToScene(Scene!);
    }

    /// <summary>vt+0x20 006EFC00 (thunk 00405515): +0xE0 vt+0x38 (Remove).</summary>
    protected internal override void Deactivate() => RenderObject.RemoveFromScene();

    /// <summary>vt+0x3C 006EFC20(unary, next) (thiscall, RET 8): next with +0x7C bit 14 (UnaryNextLinkToRObj) -&gt;
    /// +0xE0's Validate_Transform (vt+0x4C), the unary's vt+0x2C(+0xE0 +0x1C, its transform); else 006E8DD0.</summary>
    protected internal override void LinkUnaryEffect(EnbEffectSourceObjectBase unary, bool next)
    {
        if (next && ((Flags >> 14) & 1) != 0)
        {
            RenderObject.ValidateTransform();
            unary.SetSourceTransform(RenderObject.Transform);
            return;
        }
        base.LinkUnaryEffect(unary, next);
    }
}

/// <summary>The 0xE4 render-object effect (vtable 00B00284, over 00B00238; constructor 006EFC70) that effect type zero
/// (006EA5E0) makes: +0xE0 its render object.</summary>
public sealed class EnbRenderObjectEffect : EnbRObjEffectObjectBase
{
    /// <summary>006EFC70(client, id, start, duration, cycle, robj) (thiscall), in its order: the 00B00238 part (<see
    /// cref="EnbRObjEffectObjectBase"/>), the vtable 00B00284, +0x7C |= 0x180.</summary>
    public EnbRenderObjectEffect(IEnbGameObjectClient? client, uint id, uint startTime, uint duration, uint cycleTime,
        EnbRenderObjClass renderObject)
        : base(client, id, startTime, duration, cycleTime, renderObject)
    {
        Flags |= 0x180;
    }

    /// <summary>vt+8 006EFF20(out, p) (RET 8; p is not read): with +0x7C bit 17 (SourceBased) the source point
    /// +0xA8..+0xB0, else the target point +0xB4..+0xBC.</summary>
    public Vector3 GetPosition() => ((Flags >> 17) & 1) != 0
        ? new Vector3(SourceX, SourceY, SourceZ)
        : new Vector3(TargetX, TargetY, TargetZ);

    public override System.Numerics.Vector3 PlaceFor(System.Numerics.Vector3 p) => GetPosition();

    /// <summary>vt+0x1C 006F0130: 006E8890, then +0xE0 vt+0x50 (Set_Transform) with 008C29B0(eye, at, 0): bit 17 the source
    /// point looking at the target point; else bit 18 (TargetCenterToPoint) with a target object that object's vt+0x24 looking
    /// at the target point; else the target point looking at the source point.</summary>
    protected internal override void Update()
    {
        base.Update();
        var source = new Vector3(SourceX, SourceY, SourceZ);
        var target = new Vector3(TargetX, TargetY, TargetZ);
        Vector3 eye, at;
        if (((Flags >> 17) & 1) != 0)
        {
            eye = source;
            at = target;
        }
        else if (((Flags >> 18) & 1) != 0 && TargetObject is { } obj)
        {
            eye = obj.GetPosition();
            at = target;
        }
        else
        {
            eye = target;
            at = source;
        }
        RenderObject.SetTransform(EnbMatrix3D.BuildTransformBetweenPoints(eye, at, 0f));
    }

    /// <summary>vt+0x28 006EFF90(id) (RET 4): with +0x7C bits 16 (ScaleToRadius) and 17 and a source object +0xE0 vt+0x164
    /// (Scale) by 1.0f / its vt+0x30; 006E80D0(id); then by the same test Scale by the (new) source's vt+0x30.</summary>
    public override void SetSourceObjectId(uint id)
    {
        if (((Flags >> 16) & 1) != 0 && ((Flags >> 17) & 1) != 0 && SourceObject is { } before)
            RenderObject.Scale(1f / before.GetDistanceRadius());
        base.SetSourceObjectId(id);
        if (((Flags >> 16) & 1) != 0 && ((Flags >> 17) & 1) != 0 && SourceObject is { } after)
            RenderObject.Scale(after.GetDistanceRadius());
    }

    /// <summary>vt+0x34 006F0060(id) (RET 4): the same with bit 16 set, bit 17 clear and the target object, around
    /// 006E81B0(id).</summary>
    public override void SetTargetObjectId(uint id)
    {
        if (((Flags >> 16) & 1) != 0 && ((Flags >> 17) & 1) == 0 && TargetObject is { } before)
            RenderObject.Scale(1f / before.GetDistanceRadius());
        base.SetTargetObjectId(id);
        if (((Flags >> 16) & 1) != 0 && ((Flags >> 17) & 1) == 0 && TargetObject is { } after)
            RenderObject.Scale(after.GetDistanceRadius());
    }

    /// <summary>Effect type zero 006EA5E0(ini, section, id, start, duration, cycle, client, scale, hsv) (cdecl; decompile
    /// In its order: BaseAssetID (00B93478, ConfigGetInteger, -1) -> CreateClientBaseAssetRenderObject 006F5140
    /// (id, client, scale, hsv); none -> ReportFailIfTriggered ("!robj" 00B7200C, 00B92F90, line 0x4D3) and null. Then
    /// ScaleToRadius (00B93468), SourceBased (00B93458), TargetCenterToPoint (00B93440), UnaryNextLinkToRObj (00B93428),
    /// ResetMappers (00B93418), each 009CB860 with false; ResetMappers -> RenderObjectMakeResourcesInstanceLocal
    /// 00496AE0(robj, 0). The 0xE4 effect 006EFC70(client, id, start, duration, cycle, robj); +0x7C bit 0x10000 / 0x20000
    /// / 0x40000 / 0x4000 / 0x8000 set or cleared by the five in that order; the creation reference of robj released (+4
    /// - 1, vt+0 at 0).</summary>
    public static EnbRenderObjectEffect? CreateFromDefinition(EnbIniClass ini, ReadOnlySpan<byte> section, uint id,
        uint startTime, uint duration, uint cycleTime, IEnbGameObjectClient? client, float scale, ReadOnlySpan<float> hsv)
    {
        int baseId = ini.GetInt(section, "BaseAssetID"u8, -1);
        var robj = EnbBaseAssetRenderObjectFactory.CreateClientBaseAssetRenderObject(baseId, client as IEnbBaseAssetClient, scale, hsv);
        if (robj is null)
        {
            EnbClientGameObject.ReportFailIfTriggered?.Invoke(0x00B7200C, 0x00B92F90, 0x4D3);
            return null;
        }
        bool scaleToRadius = ini.GetBool(section, "ScaleToRadius"u8, false);
        bool sourceBased = ini.GetBool(section, "SourceBased"u8, false);
        bool targetCenterToPoint = ini.GetBool(section, "TargetCenterToPoint"u8, false);
        bool unaryNextLinkToRObj = ini.GetBool(section, "UnaryNextLinkToRObj"u8, false);
        bool resetMappers = ini.GetBool(section, "ResetMappers"u8, false);
        if (resetMappers)
            EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(robj, false);
        var effect = new EnbRenderObjectEffect(client, id, startTime, duration, cycleTime, robj);
        effect.Flags = scaleToRadius ? effect.Flags | 0x10000u : effect.Flags & 0xFFFEFFFFu;
        effect.Flags = sourceBased ? effect.Flags | 0x20000u : effect.Flags & 0xFFFDFFFFu;
        effect.Flags = targetCenterToPoint ? effect.Flags | 0x40000u : effect.Flags & 0xFFFBFFFFu;
        effect.Flags = unaryNextLinkToRObj ? effect.Flags | 0x4000u : effect.Flags & 0xFFFFBFFFu;
        effect.Flags = resetMappers ? effect.Flags | 0x8000u : effect.Flags & 0xFFFF7FFFu;
        robj.ReleaseRef();
        return effect;
    }
}
