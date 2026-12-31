using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The avatar's frame update vt+0x1C4 = 00783B50 (00783B50..00784482).</summary>
public partial class EnbClientAvatarObject
{
    /// <summary>vt+0x1C4 = 00783B50 (thunk 0040F45C, vtable 00B044D0 slot 0x1C4), in the asm order: +0x204 0 -&gt;
    /// nothing; +0xE4 equal to the frames ended (00BFAE58) -&gt; nothing; else +0xE4 = 00BFAE58. +0x2BC, +0x2B8 or
    /// +0xF4 null -&gt; LogErrorMessage("Avatar Animation" 00B9D364, 00BDA908, 00B9CE74, 0x957, "Invalid avatar
    /// objects %x %x %x" 00B9D3EC) and return. Then 00788900 (<see cref="FollowWaypoints"/>) and 007897D0
    /// (<see cref="UpdateTimedSwap"/>), the frame step
    /// (<see cref="FrameStep"/>), the motion (<see cref="StepMotion"/>), the timers (<see cref="StepTimers"/>), the
    /// +0x2EC countdown (<see cref="StepNameCountdown"/>), 00783620(dt) (<see cref="StepFrame"/>) and 007854B0(dt) (<see cref="StepHead"/>), the
    /// +0x208 state (<see cref="StepState"/>) and the +0x2E4 head pick (<see cref="PickHead"/>).</summary>
    public virtual void AnimateFrame()
    {
        if (F204 == 0) return;
        if (FE4 == EnbWW3D.FrameCount) return;
        FE4 = EnbWW3D.FrameCount;
        if (F2BC is null || F2B8 is null || Nlp is null)
        {
            EnbRetailReport.LogErrorMessage(0x00B9D364, 0x00BDA908, 0x00B9CE74, 0x957, 0x00B9D3EC, 0);
            return;
        }
        FollowWaypoints();
        UpdateTimedSwap();
        var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
        float dt = FrameStep(dx8.TextureClock - dx8.PreviousTextureClock, out bool clamped);
        StepMotion(dt, clamped);
        StepTimers(dt);
        StepNameCountdown(dt);
        StepFrame(dt);
        StepHead(dt);
        StepState();
        PickHead();
    }

    /// <summary>006ACF50(DAT_00BE66C8, name) (thunk 00409345; <see cref="EnbTutorialManager.StartStep"/>): the name's bytes
    /// on the stack.</summary>
    private static void PlayNamed(string name)
    {
        Span<byte> bytes = stackalloc byte[name.Length];
        System.Text.Encoding.Latin1.GetBytes(name, bytes);
        EnbTutorialManager.Current!.StartStep(bytes);
    }

    /// <summary>00783B50's frame step (raw 00783BB2..00783BF0): dt = FILD qword (00BFAE3C - 00BFAE40, unsigned) *
    /// 0.001f (00AEDC40), stored as a float; above 0.25f (00AE7A38) -&gt; dt = 0.25f and the clamp flag (CL) set.</summary>
    public static float FrameStep(uint elapsed, out bool clamped)
    {
        float dt = (float)((double)elapsed * 0.001f);
        clamped = false;
        if (dt > 0.25f)
        {
            dt = 0.25f;
            clamped = true;
        }
        return dt;
    }

    /// <summary>00783B50's motion (raw 00783BF2..007841AE), in the asm order. +0x2F8 0 and +0x308 equal to 0 (or
    /// unordered) -&gt; only the transform. Else a = 30f (00B04490) * dt; +0x360 / +0x364 / +0x368 = 0; +0x308 above 0
    /// with +0x2F4 set -&gt; a = (25f / 10f) * a. The turn t = 2f (00B04488) * dt, 0f (00AE7244) when clamped; +0x320
    /// (the +0x318 list's size) set and +0x20C not 2 -&gt; t *= 3f (00AE7960); +0x2FC below the double 0.25 (00B04730)
    /// -&gt; t = t * (+0x2FC * 4f (00AEA664)). Bit 4 -&gt; <see cref="Rotate"/>(t), else bit 8 -&gt; Rotate(-t). Then
    /// s = 1f (00B0448C) * +0x300 * dt, 0f when clamped: bit 0x10 -&gt; +0x30C = +0x30C - s, -0.8f (00B0472C) when not
    /// above it; else bit 0x20 -&gt; +0x30C = s + +0x30C, 0.4f (00AEEA9C) when not below it. y = 2f * +0x304 * dt: bit
    /// 0x40 -&gt; +0x310 = +0x310 - y, else bit 0x80 -&gt; +0x310 = y + +0x310. Bit 1 or (else) bit 2: +0x20C 2 with
    /// +0x210 0 -&gt; +0x20C = 0, +0x214 = 1, +0x208 = 2; +0x20C not 1 -&gt; only the transform; bit 1: v = a + +0x308,
    /// capped at 25f (00B04480) with +0x2F4 set, else at 10f (00B04484); bit 2: v = +0x308 - a, floored at -10f.
    /// Neither: +0x308 0 -&gt; only the transform; above 0: v = +0x308 - a floored at 0f; below: v = a + +0x308 capped
    /// at 0f. +0x308 = v, then the velocity (<see cref="Velocity"/>). Last, +0x36C 0 -&gt; vt+0x50(+0x330).</summary>
    public void StepMotion(float dt, bool clamped)
    {
        if (F2F8 != 0 || !X87Equal(F308, 0f))
            Move(dt, clamped);
        if (F36C == 0) SetTransform(F330Matrix());
    }

    private void Move(float dt, bool clamped)
    {
        float a = 30f * dt;
        F360 = 0f; F364 = 0f; F368 = 0f;
        if (F308 > 0f && F2F4 != 0) a = (25f / 10f) * a;
        float t = 2f * dt;
        if (clamped) t = 0f;
        if (Way318.Count != 0 && F20C != 2) t *= 3f;
        if ((double)F2FC < 0.25) t = t * (F2FC * 4f);
        if ((F2F8 & 4) != 0) Rotate(t);
        else if ((F2F8 & 8) != 0) Rotate(-t);
        float s = 1f * F300 * dt;
        if (clamped) s = 0f;
        uint flags = (uint)F2F8;
        if ((flags & 0x10) != 0)
        {
            float v = F30C - s;
            if (!(v > -0.8f)) v = -0.8f;
            F30C = v;
        }
        else if ((flags & 0x20) != 0)
        {
            float v = s + F30C;
            if (v >= 0.4f) v = 0.4f;
            F30C = v;
        }
        float y = 2f * F304 * dt;
        if ((flags & 0x40) != 0) F310 = F310 - y;
        else if ((flags & 0x80) != 0) F310 = y + F310;
        if ((flags & 1) != 0 || (flags & 2) != 0)
        {
            if (F20C == 2 && F210 == 0)
            {
                F20C = 0;
                F214 = 1;
                F208 = 2;
            }
            if (F20C != 1) return;
            float v;
            if ((flags & 1) != 0)
            {
                v = a + F308;
                if (F2F4 != 0) { if (!(25f >= v)) v = 25f; }
                else if (!(10f >= v)) v = 10f;
            }
            else
            {
                v = F308 - a;
                if (-10f > v) v = -10f;
            }
            F308 = v;
        }
        else
        {
            if (X87Equal(F308, 0f)) return;
            if (F308 > 0f)
            {
                float v = F308 - a;
                if (0f > v) v = 0f;
                F308 = v;
            }
            else if (F308 < 0f)
            {
                float v = a + F308;
                if (!(0f >= v)) v = 0f;
                F308 = v;
            }
        }
        Velocity(F308, dt);
    }

    /// <summary>The x87 FCOMP / TEST AH,0x40 equality: equal or unordered.</summary>
    private static bool X87Equal(float a, float b) => a == b || float.IsNaN(a) || float.IsNaN(b);

    /// <summary>00783B50's turn of the +0x330 matrix about z (raw 00783CC4..00783DE9): c = FCOS(angle) stored as a
    /// float, s = FSIN(angle) kept on the stack; per row (+0x330 / +0x340 / +0x350): x' = y * s + x * c, y' = y * c -
    /// x * s.</summary>
    public void Rotate(float angle)
    {
        float c = (float)Math.Cos(angle);
        double s = Math.Sin(angle);
        for (int r = 0; r < 12; r += 4)
        {
            float x = F330[r], y = F330[r + 1];
            F330[r] = (float)(y * s) + x * c;
            F330[r + 1] = y * c - (float)(x * s);
        }
    }

    /// <summary>00783B50's velocity (raw 00783F20..00784195): +0x364 = (+0x340 * v) * dt, +0x360 = (+0x330 * v) *
    /// dt, +0x368 = (+0x350 * v) * dt; then +0x33C = +0x360 + +0x33C, +0x34C = +0x364 + +0x34C, +0x35C = +0x368 +
    /// +0x35C.</summary>
    private void Velocity(float v, float dt)
    {
        F364 = F330[4] * v * dt;
        F360 = F330[0] * v * dt;
        F368 = F330[8] * v * dt;
        F330[3] = F360 + F330[3];
        F330[7] = F364 + F330[7];
        F330[11] = F368 + F330[11];
    }

    /// <summary>+0x330..+0x35C as the 3x4 matrix vt+0x50 reads (rows +0x330 / +0x340 / +0x350).</summary>
    private EnbMatrix3D F330Matrix() => new()
    {
        M11 = F330[0], M12 = F330[1], M13 = F330[2], M14 = F330[3],
        M21 = F330[4], M22 = F330[5], M23 = F330[6], M24 = F330[7],
        M31 = F330[8], M32 = F330[9], M33 = F330[10], M34 = F330[11],
    };

    /// <summary>00783B50's timers (raw 007841B1..00784258): +0x231 or +0x232 set -&gt; +0x22C = 0; else +0x208 0,
    /// +0x210 0 and +0x230 set -&gt; +0x22C = dt + +0x22C. +0x233 set: +0x228 = dt + +0x228; n = __ftol(+0x228 * 20f
    /// (00B04728)); n above 0 -&gt; +0x228 = +0x228 - FILD n * 0.05f (00AE9AE4), +0x29C set -&gt; 00781410(0, n),
    /// +0x29D set -&gt; 00781570(0, n).</summary>
    public void StepTimers(float dt)
    {
        if (F231 == 0 && F232 == 0)
        {
            if (F208 == 0 && F210 == 0 && F230 != 0) F22C = dt + F22C;
        }
        else F22C = 0f;
        if (F233 == 0) return;
        float t = dt + F228;
        F228 = t;
        int n = (int)(t * 20f);
        if (n <= 0) return;
        F228 = t - (float)n * 0.05f;
        if (F29C != 0) BlendBodyWeights(0, n);
        if (F29D != 0) BlendHeadWeights(0, n);
    }

    /// <summary>00783B50's +0x2EC countdown (raw 0078425A..007842A7): +0x2EC set and (+0x2BC null or its vt+0x180
    /// Is_Hidden 0): +0x2F0 = +0x2F0 - dt; below 0 (or unordered) -&gt; 006ACF50(00BE66C8, +0x2EC)
    /// (<see cref="PlayNamed"/>) and +0x2F0 = 60f (0x42700000).</summary>
    public void StepNameCountdown(float dt)
    {
        if (F2EC is null) return;
        if (F2BC is not null && F2BC.IsHidden()) return;
        float t = F2F0 - dt;
        F2F0 = t;
        if (!(t >= 0f))
        {
            PlayNamed(F2EC);
            F2F0 = 60f;
        }
    }

    /// <summary>00783B50's state step (raw 007842C5..007843E5): +0xC4 set -&gt; nothing. +0x214 set -&gt; +0x214 = 0,
    /// +0x248 = 0; else +0xC0 set with +0xC8 0 -&gt; nothing. Then by +0x208 (unsigned, above 3 nothing; jump table
    /// 00784484): 0: +0x204 2 -&gt; +0x204 = 0; else the AvatarData's +8 (+0x100) 0 -&gt; 00781EA0
    /// (<see cref="PickIdleAnimation"/>); else 006AD350(00BE66C8) with the NLP parse, 007861B0, 00784700 and
    /// 00782200 (<see cref="PickQueuedLine"/>); 1: 00782200 (<see cref="StepTalk"/>), 2: 007826A0 (<see cref="StartLocomotion"/>), 3:
    /// 00782850 (<see cref="SitOrStand"/>).</summary>
    public void StepState()
    {
        if (FC0[1] is not null) return;
        if (F214 != 0)
        {
            F214 = 0;
            F248 = 0;
        }
        else if (FC0[0] is not null && FC8[0] == 0) return;
        switch ((uint)F208)
        {
            case 0:
                if (F204 == 2)
                {
                    F204 = 0;
                    break;
                }
                PickQueuedLine();
                break;
            case 1:
                StepTalk();
                break;
            case 2:
                StartLocomotion();
                break;
            case 3:
                SitOrStand();
                break;
        }
    }

    /// <summary>00783B50's tail (raw 007843E5..00784446): +0x2E4 null -&gt; nothing; 008190D0 then 00819280
    /// (<see cref="EnbClientDateWindow.Decide"/>) set -&gt; +0x2E4 vt+0x184(0), +0x2B8 vt+0x184(1); else +0x2E4
    /// vt+0x184(1), +0x2B8 vt+0x184(0).</summary>
    public void PickHead()
    {
        if (F2E4 is null) return;
        if (EnbClientDateWindow.Instance().Decide())
        {
            F2E4.SetHidden(false);
            F2B8!.SetHidden(true);
            return;
        }
        F2E4.SetHidden(true);
        F2B8!.SetHidden(false);
    }
}
