using System.Buffers.Binary;
using System.Runtime.InteropServices;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>The avatar update's idle pick (00784324..007843CA): the tutorial manager's next line (006AD350), the NLP parse
/// into +0xE8, 007861B0 (the line's speech) and 00784700 (the +0xE8 command walk).</summary>
public partial class EnbClientAvatarObject
{
    /// <summary>00783B50's state 0 past its +0x204 test (raw 00784324..007843D3): +0x100 0 -&gt; 00781EA0
    /// (<see cref="PickIdleAnimation"/>). Else q = 006AD350(DAT_00BE66C8) (thunk 00418980); none -&gt; 00781EA0. Else,
    /// with +0xF4: +0xE8 vt+0x10 (Clear), +0xF4 vt+4 (0078F690) of (q's +4 text, its strlen (REPNE SCASB), &amp;+0x114,
    /// &amp;+0xE8), +0xE8 vt+0x24 (the end entry). Then 007861B0(q's +0 speech) (thunk 0040D314), +0x215 = q's +8 byte,
    /// 00784700 (thunk 0040A5AB), +0x24C = -1, 00782200 (thunk 00419321, <see cref="StepTalk"/>).</summary>
    public void PickQueuedLine()
    {
        if (AvatarData.ReadInt32(0x100 - 0xF8) == 0)
        {
            PickIdleAnimation();
            return;
        }
        var line = EnbTutorialManager.Current!.NextLine();
        if (line is null)
        {
            PickIdleAnimation();
            return;
        }
        if (Nlp is { } nlp)
        {
            FE8.Clear();
            byte[] text = line.Text!;
            ref int mood = ref MemoryMarshal.Cast<byte, int>(AvatarData.Bytes.AsSpan(0x114 - 0xF8, 4))[0];
            nlp.ParseText(text, EnbNlpCrt.StrLen(text), ref mood, FE8);
            FE8.End();
        }
        PlaySpeech(line.Speech);
        F215 = line.SkipBlend;
        WalkCommands();
        F24C = -1;
        StepTalk();
    }

    /// <summary>007861B0(name) (thiscall RET 4, thunk 0040D314): +0x2E8 set -&gt; its vt+0xA0(1), released (the +0x10
    /// part's count), +0x2E8 = 0. s = LoadAudioResource 0043ED30(name, 1) (thunk 00411B99) into the local holder
    /// (006A25E0, a plain store); s set -&gt; its count + 1 (+0x14); the old +0x2E8 released when set; +0x2E8 = s; the
    /// holder released.</summary>
    public void PlaySpeech(byte[]? name)
    {
        if (F2E8 is { } old)
        {
            old.SlotA0(1);
            F2E8?.Release();
            F2E8 = null;
        }
        var held = EnbRslSoundSystem.LoadAudioResource(name, 1);
        held?.AddRef();
        F2E8?.Release();
        F2E8 = held;
        held?.Release();
    }

    /// <summary>00784700 (fastcall, thunk 0040A5AB): p = +0xE8 vt+0 (its data); none -&gt; return. Each +0x2A4 line that
    /// is set through 00781C10(line, 1) (its text freed, the line freed), then 0078A510(+0x2A0) (end = begin). The mood m
    /// = -1 (EDX). Then per entry (+0 the type, MOVSX; +1 the value; +2 the length, a short; the next entry at + length +
    /// 4), the type unsigned above 8 skipped (the jump table 00784974): 0: +0x210 not 1 / 2 and +0x20C 2 -&gt; m = the
    /// value (MOVSX). 1 / 2: the value set, +0x210 not 1 / 2 and +0x20C 2 -&gt; 00781880(the value, the entry's text (1)
    /// or "" 00BDA908 (2), m) (<see cref="QueueLine"/>), +0x208 = 1, m = -1. 3: +0x114 = the value (MOVSX). 4: +0x210 0
    /// -&gt; +0x210 = 1, +0x22C = 0, +0x244 = 0, +0x208 = 3, +0x214 = 1, +0x20C = 2. 5: +0x210 3 -&gt; +0x210 = 2, +0x208
    /// = 3, +0x214 = 1. 6: +0x20C 2 and +0x210 0 -&gt; +0x20C = 0, +0x214 = 1, +0x208 = 2. 7: +0x20C not 2 -&gt; +0x208 =
    /// 0, +0x20C = 2, +0x214 = 1. 8: the end: +0x210 1 or 2, +0x20C not 2, or +0x204 1 with m negative -&gt; return; else
    /// 00781880(0078F640(+0xF4, "breathe1" 00B9D2B0), "", m), +0x314 = 1, +0x208 = 1.</summary>
    public unsafe void WalkCommands()
    {
        byte* p = FE8.Data();
        if (p == null) return;
        // 00781C10(line, 1) per set line frees it; 0078A510 then sets end = begin (the storage kept).
        F2A4.Erase(0, F2A4.Count);
        byte* end = p + FE8.Length();
        int mood = -1;
        while (true)
        {
            sbyte type = (sbyte)p[0];
            switch (type)
            {
                case 0:
                    if (F210 != 1 && F210 != 2 && F20C == 2) mood = (sbyte)p[1];
                    break;
                case 1:
                case 2:
                    if (p[1] != 0 && F210 != 1 && F210 != 2 && F20C == 2)
                    {
                        QueueLine((sbyte)p[1], type == 1 ? new ReadOnlySpan<byte>(p + 4, (int)(end - (p + 4))) : ""u8, mood);
                        F208 = 1;
                        mood = -1;
                    }
                    break;
                case 3:
                    BinaryPrimitives.WriteInt32LittleEndian(AvatarData.Bytes.AsSpan(0x114 - 0xF8), (sbyte)p[1]);
                    break;
                case 4:
                    if (F210 == 0)
                    {
                        F210 = 1;
                        // +0x22C: the dword 0 (0f).
                        F22C = 0f;
                        F244 = 0;
                        F208 = 3;
                        F214 = 1;
                        F20C = 2;
                    }
                    break;
                case 5:
                    if (F210 == 3)
                    {
                        F210 = 2;
                        F208 = 3;
                        F214 = 1;
                    }
                    break;
                case 6:
                    if (F20C == 2 && F210 == 0)
                    {
                        F20C = 0;
                        F214 = 1;
                        F208 = 2;
                    }
                    break;
                case 7:
                    if (F20C != 2)
                    {
                        F208 = 0;
                        F20C = 2;
                        F214 = 1;
                    }
                    break;
                case 8:
                    if (F210 == 1 || F210 == 2 || F20C != 2) return;
                    if (F204 == 1 && mood < 0) return;
                    int number = Nlp!.GetBodyAnimNumber("breathe1\0"u8);
                    QueueLine((sbyte)number, ""u8, mood);
                    F314 = 1;
                    F208 = 1;
                    return;
            }
            p += *(short*)(p + 2) + 4;
        }
    }
}
