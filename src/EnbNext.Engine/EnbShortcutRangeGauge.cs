using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The ring in a slot that tells how far the target is from the range of the skill or the weapon (0x18 bytes, no vtable; shortcut_range_gauge.cpp): hidden without a target;
/// still at more than twice the range; closing in sixteen pictures from there to the range; turning within it, faster the nearer. A sound tells that the target is within the range.
/// Made with what draws a skill (006A6250) and an item (0068DCC0) in a slot, one each. Type: +0x18.</summary>
public sealed class EnbShortcutRangeGauge
{
    /// <summary>00B91270: shortcut_range_gauge.cpp.</summary>
    private const uint File = 0x00B91270;
    /// <summary>00AEC884: a quarter of a turn, after which the ring looks as before.</summary>
    private const float Quarter = 1.5707964f;

    /// <summary>+0: the ring ("if_targ"), counted.</summary>
    public EnbRenderObjClass? Ring00;
    /// <summary>+4: which of its pictures is shown.</summary>
    public EnbUvFrameController Pictures04;
    /// <summary>+8.</summary>
    public int Picture08 = -1;
    /// <summary>+0xC: how far it is turned.</summary>
    public float Angle0C;
    /// <summary>+0x10: the sound that was started, counted.</summary>
    public IEnbRslSound? Sound10;
    /// <summary>+0x14: 0 nothing was told, 1 not within the range, 2 within it.</summary>
    public int Told14;

    /// <summary>006A3D60(slot's object) (thunk 0040919C, RET 4): the ring goes on the bone of the slot's object, in what holds it. None is reported ("!RenderObject" 00B76D58, line
    /// 0x30).</summary>
    public EnbShortcutRangeGauge(EnbRenderObjClass slot)
    {
        Ring00 = EnbW3DAssetManager.Instance!.CreateRenderObj("if_targ");
        if (Ring00 is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B76D58, File, 0x30);
            return;
        }
        EnbRenderObjectInstanceLocal.MakeResourcesInstanceLocal(Ring00, false);
        var holder = slot.GetContainer() ?? slot;
        holder.AddSubObjectToBone(Ring00, holder.GetSubObjectBoneIndex(slot));
        Pictures04 = new EnbUvFrameController(Ring00, 0, 0);
        Update(1f, 0f, 0, false);
    }

    /// <summary>006A3F10, the destructor: the ring stays where it hangs until that goes away.</summary>
    public void Destroy()
    {
        if (Pictures04.Present) Pictures04.Release();
        Ring00?.ReleaseRef();
        Ring00 = null;
        StopSound();
    }

    private void StopSound()
    {
        if (Sound10 is null) return;
        Sound10.SlotA0(1);
        Sound10.Release();
        Sound10 = null;
        Told14 = 0;
    }

    /// <summary>006A4020(distance, range, target, tell) (thunk 00415D07, RET 0x10; raw), once a frame. <paramref name="target"/>: 0 none, 1 one it does not work on, else one it works
    /// on. Both without an end: the angle would be no number, and retail leaves the ring as it is for good; here it is hidden.</summary>
    public void Update(float distance, float range, int target, bool tell)
    {
        if (!Pictures04.Present) return;
        var ring = Ring00!;
        float twice = range + range;
        if (target == 0 || !(distance >= 0f) || !(range > 0f) || float.IsInfinity(distance) && float.IsInfinity(twice))
        {
            if (!ring.IsHidden()) ring.SetHidden(true);
            StopSound();
            return;
        }
        if (ring.IsHidden()) ring.SetHidden(false);
        float angle = Angle0C;
        int picture = Picture08;
        if (distance > twice)
        {
            Picture08 = 0;
            StopSound();
        }
        else if (distance > range)
        {
            float past = distance - range;
            past /= range;
            past = 1f - past;
            Picture08 = unchecked((int)EnbX87.Ftol(past * 15f));
            Angle0C = Angle0C > 0.0001f ? Angle0C * 0.8f : 0f;
            if (tell) Tell(1);
        }
        else if (target == 1)
        {
            Picture08 = 14;
            if (tell) Tell(1);
        }
        else
        {
            Picture08 = 15;
            var dx8 = EnbW3DAssetManager.Instance!.Dx8!;
            float turn = EnbX87.MulU32(unchecked(dx8.TextureClock - dx8.PreviousTextureClock), 0.002f);
            float near = distance / range;
            near = 1f - near;
            turn *= near;
            Angle0C = turn + Angle0C;
            if (Angle0C > Quarter) Angle0C = (float)((double)Angle0C % (double)Quarter);
            if (tell) Tell(2);
        }
        if (Picture08 != picture) Pictures04.SetFrame(Picture08);
        if (Angle0C == angle) return;
        ring.ValidateTransform();
        var place = EnbMatrix3D.Identity;
        (place.M14, place.M24, place.M34) = (ring.Transform.M14, ring.Transform.M24, ring.Transform.M34);
        double turned = -Angle0C;
        float cos = (float)Math.Cos(turned), sin = (float)Math.Sin(turned);
        place.M11 = cos;
        place.M12 = 0f - sin;
        place.M21 = sin + 0f;
        place.M22 = cos;
        ring.SetTransform(in place);
    }

    /// <summary>006A43D0(what) (thunk 00403567, RET 4): the old sound ends; within the range one is started ("weapon_range_green_1.wav").</summary>
    private void Tell(int what)
    {
        if (Told14 == what) return;
        StopSound();
        if (what != 1) Sound10 = EnbRslSoundSystem.LoadAudioResource("weapon_range_green_1.wav"u8, 1);
        Told14 = what;
    }
}
