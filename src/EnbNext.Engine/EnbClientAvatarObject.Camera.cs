using EnbNext.RetailMath;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

// Where the camera of a station stands for a person. The x87 works at 24 bits, so each step is a float; a cosine that stays on the stack is not rounded.
public partial class EnbClientAvatarObject
{
    // 00AE7240, 00B04748, 00AED028, 00AEEA94, 00AE7930.
    private const float Over = 1f, BehindHim = -11f, Down = 0.3f, OverHead = 0.2f, BeforeHead = 0.5f;

    /// <summary>00787A90(out) (RET 4): behind him, as he turns the camera (+0x310, +0x30C), two above his height, or, without the third person (+0x2F5), what he sees himself. He stands where +0x330 says. (Without a body retail reads through a null; here it is where he is.)</summary>
    public EnbMatrix3D GetCameraPlace()
    {
        if (F2F5 == 0) return GetEyes();
        SetTransform(F330Matrix());
        if (F2BC is null) return F330Matrix();
        var m = F2BC.GetBoneTransform("skel_reference");        // 00B9CFAC
        float height = F234 + Over + m.M34 + Over;
        float c = (float)Math.Cos(F310), s = (float)Math.Sin(F310);
        TurnAside(ref m.M11, ref m.M12, c, s);
        TurnAside(ref m.M21, ref m.M22, c, s);
        TurnAside(ref m.M31, ref m.M32, c, s);
        m.M14 += m.M11 * BehindHim;
        m.M24 += m.M21 * BehindHim;
        m.M34 = height + m.M31 * BehindHim;
        float angle = F30C + Down;
        TurnDown(ref m, Math.Cos(angle), (float)Math.Sin(angle));
        return m;

        static void TurnAside(ref float x, ref float y, float c, float s) => (x, y) = (y * s + x * c, y * c - x * s);
    }

    /// <summary>00786EB0(out) (RET 4): before his head and a little over it, but on the axis of his body.</summary>
    private EnbMatrix3D GetEyes()
    {
        SetTransform(F330Matrix());
        if (F2BC is null) return F330Matrix();
        float head = F2BC.GetBoneTransform("K_HEAD").M34;       // 00B9CF80
        var m = F2BC.GetBoneTransform("skel_reference");
        float height = head - m.M34 + OverHead + m.M34;
        m.M14 += m.M11 * BeforeHead;
        m.M24 += m.M21 * BeforeHead;
        m.M34 = height + m.M31 * BeforeHead;
        TurnDown(ref m, (float)Math.Cos(F30C), (float)Math.Sin(F30C));
        return m;
    }

    /// <summary>00787450(out, person) (RET 8): the camera for a talk with somebody: 3.5 beside and behind this one and 8.5 above, it looks at the middle between the two, 7 above. Without a body retail reads through a null; here it is where he is.</summary>
    public EnbMatrix3D GetTalkCamera(EnbClientAvatarObject other)
    {
        SetTransform(F330Matrix());
        if (F2BC is null || other.F2BC is null) return F330Matrix();
        var (a, b) = (F2BC.GetBoneTransform("skel_reference"), other.F2BC.GetBoneTransform("skel_reference"));
        float middleX = (b.M14 + a.M14) * 0.5f, middleY = (b.M24 + a.M24) * 0.5f, middleZ = (b.M34 + a.M34) * 0.5f;
        var (x, y, z) = Unit(middleX - a.M14, middleY - a.M24, middleZ - a.M34);
        middleZ += 7f;          // 00AFE150
        float atX = -x * 3.5f + (a.M14 - (0f - y) * 3.5f), atY = -y * 3.5f + (a.M24 - (x - 0f) * 3.5f), atZ = -z * 3.5f + (a.M34 - 0f * 3.5f) + 8.5f;      // 00B04750, 00B0474C
        (x, y, z) = Unit(middleX - atX, middleY - atY, middleZ - atZ);
        float sideX = 0f - y, sideY = x - 0f;
        var m = new EnbMatrix3D
        {
            M11 = x, M12 = sideX, M13 = 0f * y - sideY * z, M14 = atX,
            M21 = y, M22 = sideY, M23 = z * sideX - 0f * x, M24 = atY,
            M31 = z, M32 = 0f, M33 = sideY * x - y * sideX, M34 = atZ,
        };
        m.RepairBasis();        // 008C3180
        return m;

        static (float X, float Y, float Z) Unit(float x, float y, float z)
        {
            float square = y * y + z * z + x * x;
            if (square == 0f) return (x, y, z);
            float r = EnbCollisionMath.InvSqrt(square);
            return (x * r, y * r, z * r);
        }
    }

    // About the second axis.
    private static void TurnDown(ref EnbMatrix3D m, double c, float s)
    {
        Turn(ref m.M11, ref m.M13, c, s);
        Turn(ref m.M21, ref m.M23, c, s);
        Turn(ref m.M31, ref m.M33, c, s);

        static void Turn(ref float x, ref float z, double c, float s)
            => (x, z) = (EnbX87.MulToFloat(x, c) - z * s, EnbX87.MulToFloat(z, c) + x * s);
    }
}
