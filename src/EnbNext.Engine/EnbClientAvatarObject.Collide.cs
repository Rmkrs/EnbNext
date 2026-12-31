using System.Numerics;
using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

// Who walks in a room does not walk through its walls. The x87 works at 24 bits, so each step is a float.
public partial class EnbClientAvatarObject
{
    /// <summary>00787F40(room) (RET 4): the last step (+0x360) once more, now against what of the room is solid (type 2): from where he was, with the box of his body a little higher. What it hits turns the step along the wall, only on the
    /// floor. True when something was in the way: the caller asks again, for the step along the wall may hit the next one.</summary>
    public bool CollideStep(EnbRenderObjClass? room)
    {
        if (room is null) return false;
        float length = MathF.Sqrt(F360 * F360 + F364 * F364 + F368 * F368);
        if (length == 0f || float.IsNaN(length)) return false;
        F330[3] = -F360 + F330[3];
        F330[7] = -F364 + F330[7];
        F330[11] = -F368 + F330[11];
        ValidateTransform();
        var bounds = new EnbAABoxClass();
        F2C0!.GetObjectBox(ref bounds);
        var box = new EnbOBBoxClass
        {
            M11 = 1f, M22 = 1f, M33 = 1f, Extent = bounds.Extent,
            Center = new Vector3(bounds.Center.X + Transform.M14, bounds.Center.Y + Transform.M24, bounds.Center.Z + 0.1f + Transform.M34),     // 00AE74F8
        };
        var world = new EnbOBBoxCollisionTest(in box, new Vector3(F360, F364, F368), new EnbCastResultStruct { Fraction = 1f }, 2);
        room.ValidateTransform();
        var at = room.Transform;
        // 0092E2F0: the same in the space of the room.
        var test = world;
        world.ToSpace(at.OrthonormalInverse(), out test.Box, out test.Move, out test.SweepMin, out test.SweepMax);
        bool hit = room.CastOBBox(ref test);
        if (hit)
        {
            var n = test.Result.Normal;
            float x = at.M13 * n.Z + n.X * at.M11 + at.M12 * n.Y, y = at.M23 * n.Z + n.X * at.M21 + at.M22 * n.Y, xx = x * x;
            if (y * y + xx != 0f)
            {
                float r = EnbCollisionMath.InvSqrt(y * y + xx);
                x *= r;
                y *= r;
            }

            // How far the rest of the step goes into the wall; and 00AE7E14 more.
            float part = test.Result.Fraction;
            float dx = part * F360 + F330[3] - (F330[3] + F360), dy = F330[7] + part * F364 - (F330[7] + F364);
            float back = dx * x + dy * y + 0.001f;
            F360 = x * back + F360;
            F364 = y * back + F364;
        }

        F330[3] += F360;
        F330[7] = F364 + F330[7];
        F330[11] = F368 + F330[11];
        return hit;
    }
}
