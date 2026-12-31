namespace EnbNext.RetailRender;

/// <summary>AABoxCollisionTestClass, as the box render objects' Cast_AABox (vt+0xD4, 009997D0 / 0099A600) read it: +0x00
/// the CastResultStruct (a pointer in retail; here the field itself), +0x04 the collision-type mask, +0x08 the collided
/// render object (written on a hit), +0x0C the swept AABoxClass (0x18), +0x24 the move, +0x30 / +0x3C the sweep's minimum /
/// maximum. The copies (0092D920) in 0092AED0 are on the stack, so the port is a value type passed by ref. No creator is
/// located in client.exe: no constructor stands beside those of 0092D920 and 0092DF40, and each call of vt+0xD4 found on a
/// render object only passes a test on (00461B50, 004803E0, 009863D0, 0098E720, 00991010, 009A5B40).</summary>
public struct EnbAABoxCollisionTest
{
    /// <summary>+0x00.</summary>
    public EnbCastResultStruct Result;
    /// <summary>+0x04: and-ed with the object's Get_Collision_Type (vt+0x1A0).</summary>
    public int CollisionType;
    /// <summary>+0x08.</summary>
    public EnbRenderObjClass? CollidedRenderObj;
    /// <summary>+0x0C.</summary>
    public EnbAABoxClass Box;
    /// <summary>+0x24.</summary>
    public System.Numerics.Vector3 Move;
    /// <summary>+0x30: the minimum corner of the box over the whole move; the AABTree walk
    /// 009B3B60 culls nodes by it.</summary>
    public System.Numerics.Vector3 SweepMin;
    /// <summary>+0x3C: the maximum corner of the same.</summary>
    public System.Numerics.Vector3 SweepMax;

    /// <summary>0092B330(v): the centre and the two sweep corners moved by v.</summary>
    public void Translate(System.Numerics.Vector3 v)
    {
        Box.Center += v;
        SweepMin += v;
        SweepMax += v;
    }

    /// <summary>0092DBD0(turn): a turn about z by quarters: 1 (x, y) -> (-y, x), 2 (-x, -y), 3 (y, -x), for the centre and the
    /// move; the extent's x and y swapped for 1 and 3; the sweep corners turned and put back in order. Any other
    /// number does nothing.</summary>
    public void Turn(int turn)
    {
        var (c, e, m, lo, hi) = (Box.Center, Box.Extent, Move, SweepMin, SweepMax);
        switch (turn)
        {
            case 1:
                (Box.Center.X, Box.Center.Y) = (-c.Y, c.X);
                (Move.X, Move.Y) = (-m.Y, m.X);
                (Box.Extent.X, Box.Extent.Y) = (e.Y, e.X);
                (SweepMin.X, SweepMin.Y) = (-hi.Y, lo.X);
                (SweepMax.X, SweepMax.Y) = (-lo.Y, hi.X);
                break;
            case 2:
                (Box.Center.X, Box.Center.Y) = (-c.X, -c.Y);
                (Move.X, Move.Y) = (-m.X, -m.Y);
                (SweepMin.X, SweepMin.Y) = (-hi.X, -hi.Y);
                (SweepMax.X, SweepMax.Y) = (-lo.X, -lo.Y);
                break;
            case 3:
                (Box.Center.X, Box.Center.Y) = (c.Y, -c.X);
                (Move.X, Move.Y) = (m.Y, -m.X);
                (Box.Extent.X, Box.Extent.Y) = (e.Y, e.X);
                (SweepMin.X, SweepMin.Y) = (lo.Y, -hi.X);
                (SweepMax.X, SweepMax.Y) = (hi.Y, -lo.X);
                break;
        }
    }

    /// <summary>0092E430(this copy, test, m), the oriented test of an axis-aligned one in m's space: the sweep box through
    /// 008C2E80; the move ((m00*x + m01*y) + m02*z, (m10*x + z*m12) + y*m11, (z*m22 + m21*y) + m20*x); the centre ((y*m01 +
    /// m00*x) + m02*z) + m03, ((z*m12 + y*m11) + m10*x) + m13, ((z*m22 + y*m21) + m20*x) + m23; the extent copied; the basis
    /// m's rotation (008C3C70). The result, type and collided object are the caller's.</summary>
    public readonly void ToOBBoxSpace(in EnbMatrix3D m, out EnbOBBoxClass box, out System.Numerics.Vector3 move,
        out System.Numerics.Vector3 sweepMin, out System.Numerics.Vector3 sweepMax)
    {
        EnbAABoxClass.TransformMinMaxAABox(m, SweepMin, SweepMax, out sweepMin, out sweepMax);
        var v = Move;
        float x = m.M11 * v.X + m.M12 * v.Y; x = x + m.M13 * v.Z;
        float y = m.M21 * v.X + v.Z * m.M23; y = y + v.Y * m.M22;
        float z = v.Z * m.M33 + m.M32 * v.Y; z = z + m.M31 * v.X;
        move = new System.Numerics.Vector3(x, y, z);
        var c = Box.Center;
        float cx = c.Y * m.M12 + m.M11 * c.X; cx = cx + m.M13 * c.Z; cx = cx + m.M14;
        float cy = c.Z * m.M23 + c.Y * m.M22; cy = cy + m.M21 * c.X; cy = cy + m.M24;
        float cz = c.Z * m.M33 + c.Y * m.M32; cz = cz + m.M31 * c.X; cz = cz + m.M34;
        box = new EnbOBBoxClass
        {
            M11 = m.M11, M12 = m.M12, M13 = m.M13, M21 = m.M21, M22 = m.M22, M23 = m.M23, M31 = m.M31, M32 = m.M32, M33 = m.M33,
            Center = new System.Numerics.Vector3(cx, cy, cz), Extent = Box.Extent,
        };
    }
}

/// <summary>OBBoxCollisionTestClass, as the box render objects' Cast_OBBox (vt+0xD8, 00999820 / 0099A670) read it: +0x00
/// the CastResultStruct, +0x04 the collision-type mask, +0x08 the collided render object, +0x0C the swept OBBoxClass
/// (0x3C), +0x48 the move, +0x54 / +0x60 the sweep's AABox min / max. Retail builds it on its creator's stack
/// (0075FB00), so the port is a value type passed by ref to every Cast_OBBox.</summary>
public struct EnbOBBoxCollisionTest
{
    private static readonly float Pad = 0.01f; // 00AE74FC

    /// <summary>OBBoxCollisionTestClass::OBBoxCollisionTestClass 0092DF40(box, move, result, type) (thiscall, RET
    /// 0x10): +0 = the result, +4 = the type, +8 = 0; the box (the basis through the 3 x 0xC element constructor
    /// 00410528, which writes nothing) and the move copied; per axis e = ((|M13*e.z| + |M12*e.y|) + |M11*e.x|) + 0.01f
    /// (row 2 / 3 alike); +0x54 = c - e, +0x60 = e + c; the end box (c + move) - e / (move + c) + e: an end maximum
    /// above +0x60 replaces it (FCOM, TEST AH,0x41: not when equal or unordered), an end minimum below +0x54 or
    /// unordered (TEST AH,0x01) replaces it. Retail's +0 points at the caller's result; the port holds the result in
    /// the test and its creator copies it back after the casts.</summary>
    public EnbOBBoxCollisionTest(in EnbOBBoxClass box, System.Numerics.Vector3 move, in EnbCastResultStruct result,
        int collisionType)
    {
        Result = result;
        CollisionType = collisionType;
        CollidedRenderObj = null;
        Box = box;
        Move = move;
        var w = box.WorldExtent();
        float ex = w.X + Pad;
        float ey = w.Y + Pad;
        float ez = w.Z + Pad;
        var c = Box.Center;
        SweepMin.Y = c.Y - ey;
        SweepMin.X = c.X - ex;
        SweepMin.Z = c.Z - ez;
        SweepMax.Y = ey + c.Y;
        SweepMax.X = ex + c.X;
        SweepMax.Z = ez + c.Z;
        float minX = (c.X + move.X) - ex;
        float minY = (c.Y + move.Y) - ey;
        float minZ = (c.Z + move.Z) - ez;
        float maxX = (move.X + c.X) + ex;
        float maxY = (c.Y + move.Y) + ey;
        float maxZ = (c.Z + move.Z) + ez;
        if (maxX > SweepMax.X) SweepMax.X = maxX;
        if (maxY > SweepMax.Y) SweepMax.Y = maxY;
        if (maxZ > SweepMax.Z) SweepMax.Z = maxZ;
        if (!(minX >= SweepMin.X)) SweepMin.X = minX;
        if (!(minY >= SweepMin.Y)) SweepMin.Y = minY;
        if (!(minZ >= SweepMin.Z)) SweepMin.Z = minZ;
    }

    /// <summary>+0x54: the minimum corner of the box over the whole move, set by the test's creator; the AABTree walk
    /// 009B3C10 culls nodes by it.</summary>
    public System.Numerics.Vector3 SweepMin;
    /// <summary>+0x60: the maximum corner of the same.</summary>
    public System.Numerics.Vector3 SweepMax;

    /// <summary>0092E2F0(this copy, test, m), MeshClass::Cast_OBBox's model-space copy: the result, type and
    /// collided object copied (here the caller passes the same result on); the sweep box through 008C2E80(m, SweepMin,
    /// SweepMax); the move rotated as ((m01*v.y + v.x*m00) + m02*v.z, (v.z*m12 + v.x*m10) + v.y*m11, (v.z*m22 +
    /// v.x*m20) + m21*v.y); the extent copied; the centre ((c.y*m01 + m00*c.x) + m02*c.z) + m03, ((c.z*m12 + c.y*m11) +
    /// m10*c.x) + m13, ((c.z*m22 + c.y*m21) + m20*c.x) + m23; the basis 008C3CF0(m, the box).</summary>
    public void ToSpace(in EnbMatrix3D m, out EnbOBBoxClass box, out System.Numerics.Vector3 move,
        out System.Numerics.Vector3 sweepMin, out System.Numerics.Vector3 sweepMax)
    {
        EnbAABoxClass.TransformMinMaxAABox(m, SweepMin, SweepMax, out sweepMin, out sweepMax);
        var v = Move;
        float x = m.M12 * v.Y + v.X * m.M11; x = x + m.M13 * v.Z;
        float y = v.Z * m.M23 + v.X * m.M21; y = y + v.Y * m.M22;
        float z = v.Z * m.M33 + v.X * m.M31; z = z + m.M32 * v.Y;
        move = new System.Numerics.Vector3(x, y, z);
        box = new EnbOBBoxClass { Extent = Box.Extent };
        var c = Box.Center;
        float cx = c.Y * m.M12 + m.M11 * c.X; cx = cx + m.M13 * c.Z; cx = cx + m.M14;
        float cy = c.Z * m.M23 + c.Y * m.M22; cy = cy + m.M21 * c.X; cy = cy + m.M24;
        float cz = c.Z * m.M33 + c.Y * m.M32; cz = cz + m.M31 * c.X; cz = cz + m.M34;
        box.Center = new System.Numerics.Vector3(cx, cy, cz);
        EnbMeshClass.MultiplyBasis(m, Box, ref box);
    }

    /// <summary>+0x00.</summary>
    public EnbCastResultStruct Result;
    /// <summary>+0x04.</summary>
    public int CollisionType;
    /// <summary>+0x08.</summary>
    public EnbRenderObjClass? CollidedRenderObj;
    /// <summary>+0x0C.</summary>
    public EnbOBBoxClass Box;
    /// <summary>+0x48.</summary>
    public System.Numerics.Vector3 Move;
}

/// <summary>AABoxIntersectionTestClass, as Intersect_AABox (vt+0xDC, 00999890 / 0099A6E0) reads it: +0x00 the
/// collision-type mask, +0x04 the AABoxClass. On its creator's stack (0075FB00): a value type, passed by in.</summary>
public struct EnbAABoxIntersectionTest
{
    /// <summary>+0x00.</summary>
    public int CollisionType;
    /// <summary>+0x04.</summary>
    public EnbAABoxClass Box;
}

/// <summary>OBBoxIntersectionTestClass, as Intersect_OBBox (vt+0xE0, 009998D0 / 0099A720) reads it: +0x00 the
/// collision-type mask, +0x04 the OBBoxClass. A value type, passed by in.</summary>
public struct EnbOBBoxIntersectionTest
{
    /// <summary>+0x00.</summary>
    public int CollisionType;
    /// <summary>+0x04.</summary>
    public EnbOBBoxClass Box;
}
