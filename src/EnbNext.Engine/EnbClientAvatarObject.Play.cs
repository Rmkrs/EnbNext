using EnbNext.RetailRender;

namespace EnbNext.Engine;

public partial class EnbClientAvatarObject
{
    /// <summary>007899F0(tag, frame, flags) (thunk 00413A39, thiscall RET 0xC), in the asm order: no NLP (+0xF4) -&gt;
    /// ReportFailIfTriggered("!Get_NLP" 00B9D54C, avatar.cpp 00B9CE74, 0xF37); no personality (+0xC) -&gt; (00B9D53C, 0xF3A);
    /// the personality's vt+0x30 (0078FC20) of the tag; a null tag -&gt; ("!anim" 00B84AD8, 0xF3D) after that call. Else the
    /// animation's name (00781D10 of the entry's +4; no entry faults there as in retail) to 007831C0, and the time as <see
    /// cref="SetAnimationFrame"/> sets it.</summary>
    public void PlayAnimation(ReadOnlySpan<byte> tag, float frame, int flags)
    {
        if (Nlp is null)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B9D54C, 0x00B9CE74, 0xF37);
            return;
        }
        if (Nlp.Personality is not { } personality)
        {
            EnbRetailReport.ReportFailIfTriggered(0x00B9D53C, 0x00B9CE74, 0xF3A);
            return;
        }
        int found = personality.FindBanim(tag);
        LoadBodyAnimation(BodyAnimName(personality.Banims![found].Value, stackalloc char[AnimNameSize]));
        SetAnimationFrame(frame, flags);
    }

    /// <summary>00789D40 (raw): the body's animation has a time set (+0xDC of the slot 1 when it holds one, else of 0).</summary>
    public bool HasAnimationTime() => FDC[FC0[1] is not null ? 1 : 0] != -1;

    /// <summary>00789C10(frame, flags) (thunk 00406D48, RET 8): the slot 1 when +0xC4 is set, else 0 when +0xC0 is, else
    /// ReportAssertionFailure("false" 00B6F5E0, 00B9CE74, 0xF50) and nothing. The frame below 0 (FCOMP, unordered counts
    /// as below): +0xD4[i] = +0xCC[i] and +0xDC[i] = flags | 1; else +0xD4[i] = the frame, +0xDC[i] = flags.</summary>
    public void SetAnimationFrame(float frame, int flags)
    {
        int i;
        if (FC0[1] is not null) i = 1;
        else if (FC0[0] is not null) i = 0;
        else
        {
            EnbRetailReport.ReportAssertionFailure(0x00B6F5E0, 0x00B9CE74, 0xF50);
            return;
        }
        if (!(frame >= 0f))
        {
            FD4[i] = FCC[i];
            FDC[i] = flags | 1;
            return;
        }
        FD4[i] = frame;
        FDC[i] = flags;
    }
}
