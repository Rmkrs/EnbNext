using System.Numerics;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The state of an object that is where a render object is, or one of its bones (0xC bytes, vtable 00B02A40, kind 0xF): the avatars in a window (006418F0) and
/// in the scripted movies (00803180).</summary>
public unsafe struct EnbRenderBonePositionState
{
    private const uint NoRenderObject = 0x00B94314, NoBone = 0x00B94900, File = 0x00B948B4;

    /// <summary>+0</summary>
    public EnbPositionState Base;
    /// <summary>+4: the render object. Retail does not count it: whoever makes the state keeps the object as long.</summary>
    public EnbManagedPointer RenderObject;
    /// <summary>+8: the bone; -1 without one, and then the object's own place counts, as for bone 0.</summary>
    public int Bone;

    private static readonly EnbPositionStateVt* s_table = MakeTable();

    private static EnbPositionStateVt* MakeTable()
    {
        var t = EnbPositionState.MakeTable(typeof(EnbRenderBonePositionState));
        t->Delete = &Delete;
        t->Kind = &Kind;
        t->GetTransform = &GetTransform;
        t->GetPosition = &GetPosition;
        t->GetVelocity = &EnbPositionState.Zero;
        t->GetTurnRate = &EnbPositionState.Zero;
        t->KeepsPrevious = &EnbPositionState.Yes;
        return t;
    }

    /// <summary>ConstructRenderBonePositionState 007192A0: the state it takes the place of is deleted. With the name of a bone: asserted that there is an object (line 0x58E) and
    /// that it has that bone, not as its root (0x592). Retail ends without the object; here there is no bone then.</summary>
    public static EnbPositionState* New(EnbRenderObjClass? renderObject, EnbPositionState* previous, string? bone)
    {
        var self = EnbRetailHeap.AllocateMemory<EnbRenderBonePositionState>();
        self->RenderObject.Construct();
        self->RenderObject.Set(renderObject);
        self->Bone = -1;
        self->Base.Vt = s_table;
        EnbPositionState.Delete(previous);
        if (bone is null) return &self->Base;
        if (renderObject is null) EnbRetailReport.ReportAssertionFailure(NoRenderObject, File, 0x58E);
        else self->Bone = renderObject.GetBoneIndex(bone);
        if (self->Bone < 1) EnbRetailReport.ReportAssertionFailure(NoBone, File, 0x592);
        return &self->Base;
    }

    // 007193A0, 007193D0
    private static void* Delete(EnbPositionState* s, byte flags)
    {
        ((EnbRenderBonePositionState*)s)->RenderObject.Clear();
        return EnbPositionState.DeletePlain(s, flags);
    }

    // 007193F0
    private static int Kind(EnbPositionState* s) => 0xF;

    // 00719410 (line 0x5A1): what the object hangs on places its parts first, but only for a bone. Without an object retail ends; the origin here.
    private static void GetTransform(EnbPositionState* s, EnbMatrix3D* result, uint time)
    {
        var self = (EnbRenderBonePositionState*)s;
        if (self->RenderObject.Get<EnbRenderObjClass>() is not { } obj)
        {
            EnbRetailReport.ReportAssertionFailure(NoRenderObject, File, 0x5A1);
            *result = EnbMatrix3D.Identity;
            return;
        }
        if (self->Bone > 0)
        {
            obj.GetContainer()?.UpdateSubObjectTransforms();
            *result = obj.GetBoneTransform(self->Bone);
            return;
        }
        obj.ValidateTransform();
        *result = obj.Transform;
    }

    // 00719550 (line 0x5B1): as above, without the parts of what it hangs on.
    private static void GetPosition(EnbPositionState* s, Vector3* result, uint time)
    {
        var self = (EnbRenderBonePositionState*)s;
        if (self->RenderObject.Get<EnbRenderObjClass>() is not { } obj)
        {
            EnbRetailReport.ReportAssertionFailure(NoRenderObject, File, 0x5B1);
            *result = Vector3.Zero;
            return;
        }
        EnbMatrix3D m;
        if (self->Bone > 0) m = obj.GetBoneTransform(self->Bone);
        else
        {
            obj.ValidateTransform();
            m = obj.Transform;
        }
        *result = new Vector3(m.M14, m.M24, m.M34);
    }
}
