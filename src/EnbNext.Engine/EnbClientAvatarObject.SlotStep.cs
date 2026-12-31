using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The avatar update's per-frame body animation step 00783620 (traced by hand from the raw: loses
/// the two-slot loop).</summary>
public partial class EnbClientAvatarObject
{
    /// <summary>00783620(dt) (thiscall RET 4; thunk in 00783B50), in the asm order. Per slot i of 2 with an animation
    /// (+0xC0[i]) not done (+0xC8[i] 0): rate = vt+0x14 (FSTP float), last = vt+0x10 - 1 (FILD); the done mark is 1.
    /// Flags +0xDC[i] not -1: the target = +0xD4[i] (bit 1) or last * +0xD4[i]; above last (FCOM, TEST AH,0x41) -&gt;
    /// last, else below 0f (00AE7244; TEST AH,1: unordered too) -&gt; 0f; bit 2 -&gt; the done mark 0; bit 4 -&gt;
    /// +0xCC[i] = target. Flags -1: the target = last. The target below the frame +0xCC[i] (or unordered) -&gt; frame =
    /// frame - rate * dt, stored, and not above the target (FCOMP, TEST AH,0x41) -&gt; frame = target and +0xC8[i] =
    /// the mark; else the target above the frame -&gt; frame = rate * dt + frame; then the target not above the frame -&gt;
    /// the same snap. Then, +0xC4 null and +0x20C not 2: r = frame / target (FSTP float); +0x238 0 with r above 0.1f
    /// (00AE74F8) or +0x238 1 with r above 0.6f (00AEC88C) -&gt; the footstep (+0x2F4 set: 0041737D -&gt; 004428E0,
    /// running; else 004156AE -&gt; 00442930, walking) of (+0x23C, &amp;+0x330), +0x238 += 1, and 1 with r above 0.6f -&gt;
    /// 2. After the loop: +0xC0 null -&gt; nothing. +0xC4 null: body (+0x2BC) vt+0x9C(+0xC0, +0xCC, 0); +0x24C above 0
    /// with the +0x2A4 vector holding a non-null first entry and (float)+0x24C below +0xCC (FILD / FCOMP, TEST AH,1:
    /// unordered too) -&gt; +0x214 = 1. Both slots: +0x21C -= dt; +0x218 below 1e-4f (00AE7840; or unordered) -&gt;
    /// ReportFailIfTriggered("BlendTime &lt; WWMATH_EPSILON" 00B9D3CC, 00B9CE74, 0x91B) and +0x218 = 0.5f (00B04494);
    /// t = +0x21C / +0x218 clamped to 0f..1f (00AE7240); u = 1f - t; v: u not below 1f -&gt; FSIN((1f - 0.5f) * pi) +
    /// the double 1.0 (00AE9AA0); u not above 0f -&gt; 1.0 - FCOS(0f * pi) (= 0); u below 0.5f (00AE7930) -&gt; 1.0 -
    /// FCOS(u * pi (00AE78F8)); else FSIN((u - 0.5f) * pi) + 1.0; body vt+0x98(+0xC0, +0xCC, +0xC4, +0xD0, v * 0.5f).
    /// +0x21C below 0f (or unordered) -&gt; +0x21C = +0x218 = 0, slot 1 promoted to slot 0 (+0xC4 referenced, +0xC0
    /// released, +0xC0..+0xDC = slot 1, +0xC8 = 0) and slot 1 cleared (released, 0, +0xC9 / +0xD0 / +0xD8 = 0, +0xE0 =
    /// -1).</summary>
    public void StepFrame(float dt)
    {
        for (int i = 0; i < 2; i++)
        {
            var anim = FC0[i];
            if (anim is null || FC8[i] != 0) continue;
            float rate = anim.GetFrameRate();
            int last = anim.GetNumFrames() - 1;
            int flags = FDC[i];
            byte mark = 1;
            float target = last;
            if (flags != -1)
            {
                float lastF = last;
                target = (flags & 1) == 0 ? target * FD4[i] : FD4[i];
                if (target > lastF)
                    target = lastF;
                else if (!(target >= 0f))
                    target = 0f;
                if ((flags & 2) != 0) mark = 0;
                if ((flags & 4) != 0) FCC[i] = target;
            }
            if (!(target >= FCC[i]))
            {
                float step = rate * dt;
                float frame = FCC[i] - step;
                FCC[i] = frame;
                if (!(frame > target))
                {
                    FCC[i] = target;
                    FC8[i] = mark;
                }
            }
            else
            {
                if (target > FCC[i])
                {
                    float step = rate * dt;
                    FCC[i] = step + FCC[i];
                }
                if (!(target > FCC[i]))
                {
                    FCC[i] = target;
                    FC8[i] = mark;
                }
            }
            if (FC0[1] is not null || F20C == 2) continue;
            float r = FCC[i] / target;
            if ((F238 == 0 && r > 0.1f) || (F238 == 1 && r > 0.6f))
            {
                var transform = F330Matrix();
                if (F2F4 != 0)
                    EnbFootstepSounds.PlayRunning(F23C, in transform);
                else
                    EnbFootstepSounds.PlayWalking(F23C, in transform);
                F238++;
                if (F238 == 1 && r > 0.6f)
                    F238 = 2;
            }
        }
        var a0 = FC0[0];
        if (a0 is null) return;
        if (FC0[1] is null)
        {
            F2BC!.SetAnimation(a0, FCC[0], 0);
            if (F24C <= 0) return;
            if (F2A4.Count == 0 || F2A4[0] is null) return;
            if (!((double)F24C >= FCC[0]))
                F214 = 1;
            return;
        }
        F21C = F21C - dt;
        if (!(F218 >= 1.0E-4f))
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B9D3CC, 0x00B9CE74, 0x91B);
            F218 = 0.5f;
        }
        float t = F21C / F218;
        if (!(t >= 0f))
            t = 0f;
        else if (t > 1f)
            t = 1f;
        float u = 1f - t;
        float v;
        if (!(u < 1f))
            v = (float)(Math.Sin((1f - 0.5f) * 3.14159274f) + 1.0);
        else if (!(u > 0f))
            v = (float)(1.0 - 1.0); // FCOS(0f * pi) of the constant 0f: the x87 result 1.0
        else if (u < 0.5f)
            v = (float)(1.0 - Math.Cos(u * 3.14159274f));
        else
            v = (float)(Math.Sin((u - 0.5f) * 3.14159274f) + 1.0);
        F2BC!.SetAnimation(FC0[0], FCC[0], FC0[1], FCC[1], v * 0.5f);
        if (F21C >= 0f) return;
        F21C = 0f;
        F218 = 0f;
        FC0[1]?.AddRef();
        FC0[0]?.ReleaseRef();
        FC0[0] = FC0[1];
        FCC[0] = FCC[1];
        FD4[0] = FD4[1];
        FDC[0] = FDC[1];
        FC8[0] = 0;
        FC0[1]?.ReleaseRef();
        FC0[1] = null;
        FC8[1] = 0;
        FCC[1] = 0f;
        FD4[1] = 0f;
        FDC[1] = -1;
    }

}
