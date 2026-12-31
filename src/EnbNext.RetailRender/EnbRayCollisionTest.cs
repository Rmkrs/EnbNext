namespace EnbNext.RetailRender;

/// <summary>RayCollisionTestClass, as MeshClass::Cast_Ray 00940530 reads it: +0x00 the CastResultStruct (a pointer in
/// retail, shared by the copy 00940530 hands the model cast; here the field itself, passed on by reference), +0x04 the
/// collision-type mask, +0x08 the collided render object (written on a hit), +0x0C the LineSegClass (0x34), byte +0x40
/// (copied into the model-space test and not read by the model cast). Retail builds it on the caller's stack and hands
/// its address down the vt+0xD0 chain: a value type passed by ref.</summary>
public struct EnbRayCollisionTest
{
    /// <summary>+0x00.</summary>
    public EnbCastResultStruct Result;
    /// <summary>+0x04: and-ed with the object's Get_Collision_Type (vt+0x1A0).</summary>
    public int CollisionType;
    /// <summary>+0x08.</summary>
    public EnbRenderObjClass? CollidedRenderObj;
    /// <summary>+0x0C.</summary>
    public EnbLineSegClass Ray;
    /// <summary>Byte +0x40.</summary>
    public byte Byte40;
}
