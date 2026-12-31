using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The avatar update's head-noise step 007854B0.</summary>
public partial class EnbClientAvatarObject
{
    /// <summary>007854B0(dt) (thiscall RET 4; called by 00783B50), in the asm order. +0x230 0 -&gt; nothing. +0x260 =
    /// dt + +0x260 (FST); n = _ftol(+0x260 * 20f (00B04728)); n 0 -&gt; nothing. +0x260 = +0x260 - n * 0.05f
    /// (00AE9AE4; FSUBR). +0x26C not below +0x270 (unsigned; JC) -&gt; with R(a, b) = 009D0000(00BDBB84, a, b): +0x270 =
    /// R(5, 30) + +0x26C, +0x264 = R(-10, 10), +0x268 = R(-5, 5) (FILD). +0x26C += 1. n above 0: a = (+0x264 + +0x250)
    /// * 0.05f, b = (+0x268 + +0x258) * 0.05f, then n times +0x254 = +0x254 * 0.95f (00AEF8F0) + a and +0x25C = +0x25C *
    /// 0.95f + b. Then p = +0x254 * the double 00AFBDD0 (pi / 180 as a float), c1 = FCOS(p), s1 = FSIN(p); y = +0x25C
    /// * 00AFBDD0, s2 = FSIN(y), c2 = FCOS(y), all stored as floats; the stack 3x4 (zeros where retail stores 0; its
    /// rows c2 * c1 - 0, 0 - s1, c1 * s2 + 0, 0 / s1 * c2 - 0, c1 - 0, s1 * s2 + 0, 0 / 0 * c2 - s2, 0 - 0, 0 * s2 +
    /// c2, 0), then the body (+0x2BC) bone i = vt+0xB0("K_Head" 00B9CEA4), vt+0xBC Capture_Bone(i), vt+0xC8
    /// Control_Bone(i, the matrix, 0).</summary>
    public void StepHead(float dt)
    {
        if (F230 == 0) return;
        float sum = dt + F260;
        F260 = sum;
        int n = (int)(sum * 20f);
        if (n == 0) return;
        float whole = n * 0.05f;
        F260 = sum - whole;
        if (!((uint)F26C < (uint)F270))
        {
            ref var random = ref EnbGameRandom.Bdbb84;
            F270 = random.Pick(5, 30) + F26C;
            F264 = random.Pick(-10, 10);
            F268 = random.Pick(-5, 5);
        }
        F26C = F26C + 1;
        if (n > 0)
        {
            float a = (F264 + F250) * 0.05f;
            float b = (F268 + F258) * 0.05f;
            float pitch = F254, yaw = F25C;
            do
            {
                pitch = pitch * 0.95f + a;
                yaw = yaw * 0.95f + b;
            } while (--n != 0);
            F25C = yaw;
            F254 = pitch;
        }
        const double Degree = 0.017453293005625408;
        float p = (float)(F254 * Degree);
        double c1x = Math.Cos(p);
        float s1 = (float)Math.Sin(p);
        float zero = 0f;
        float c1 = (float)(c1x + zero);
        float m01 = zero - s1;
        float m11 = (float)(c1x - zero);
        float m21 = zero - zero;
        float y = (float)(F25C * Degree);
        float s2 = (float)Math.Sin(y);
        float c2 = (float)Math.Cos(y);
        var m = new EnbMatrix3D
        {
            M11 = c2 * c1 - zero, M12 = m01, M13 = c1 * s2 + zero, M14 = 0f,
            M21 = s1 * c2 - zero, M22 = m11, M23 = s1 * s2 + zero, M24 = 0f,
            M31 = zero * c2 - s2, M32 = m21, M33 = zero * s2 + c2, M34 = 0f,
        };
        var body = F2BC!;
        int bone = body.GetBoneIndex("K_Head");
        body.CaptureBone(bone);
        body.ControlBone(bone, in m, false);
    }
}
