using System.Buffers;
using System.Buffers.Binary;
using System.Buffers.Text;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

/// <summary>A queued avatar line (0xC, AllocateMemory'd by 00781880): +0 the body animation number (a signed byte), +4
/// the text (DuplicateCString), +8 the mood (-1: keep). Freed by 00781C10 (the text, then the line).</summary>
public sealed class EnbAvatarQueuedLine
{
    /// <summary>+0</summary>
    public sbyte Number;
    /// <summary>+4: the C string with its 0.</summary>
    public byte[] Text = [0];
    /// <summary>+8</summary>
    public int Mood;
}

/// <summary>The avatar update's state cases 1 / 2 / 3: 00782200, 007826A0, 00782850, with 00781880, 007829B0 and
/// the NLP's 0078EE00.</summary>
public partial class EnbClientAvatarObject
{
    /// <summary>00781880(number, text, mood) (thiscall RET 0xC): a 0xC line (+0 the number, +4 DuplicateCString of the
    /// text, +8 the mood) appended to the +0x2A4 vector (insert at the end; a full storage grows to size + max(size, 1),
    /// the old one freed).</summary>
    public void QueueLine(sbyte number, ReadOnlySpan<byte> text, int mood)
    {
        int length = EnbIniClass.StrLen(text);
        var copy = new byte[length + 1];
        text[..length].CopyTo(copy);
        F2A4.PushBack(new EnbAvatarQueuedLine { Number = number, Text = copy, Mood = mood });
    }

    /// <summary>00782200 (fastcall), in the asm order: the local SharedString reset; +0x220 = 0,
    /// +0x250 / +0x258 / +0x264 / +0x268 = 0. +0x248 above 0: n = 0078EE00(+0xF4, +0x248, +0x210 != 0) (<see
    /// cref="EnbPlayerNlp.TalkAnimNumber"/>), 00781D10(n) into the string, its text (or "" 00AE70A4) to 007831C0; then
    /// the frames of +0xC4 (vt+0x10) when set, else of +0xC0; +0x248 = +0x248 - frames, 0 when negative (SETS / DEC /
    /// AND). Else, with the +0x2A4 vector's storage set, a size and a first line q: +0x210 set -&gt; s = (+0xF4 +0xC)
    /// vt+0x18 (the speech delay), the codes of q's text (00791400 on [00BE856C] + 0x10, 0xFF), n = 0078EE00(+0xF4, codes
    /// * s, 1); else n = q's +0 (MOVSX), q's +8 not negative -&gt; +0x114 = it, +0x22C = 0, +0x244 = 0. 00781D10(n) into
    /// the string, 007831C0 of its text; +0xBC set and +0xC0 or +0xC4 set: 009886B0(+0xBC), 00782FF0(q's text),
    /// 00781D10(n) again, 007829B0 of its text (<see cref="LoadFacialKeys"/>) false -&gt; 00782CA0; 00783470. q is found
    /// in the vector by index and erased there (0078A850 moves the rest down, 0078A650 destroys nothing, end - 4), then
    /// 00781C10(q, 1). After the queue (also with none): the storage null, the size 0 or the first line null, and +0x248
    /// 0 -&gt; +0x208 = 0. The string released.</summary>
    public void StepTalk()
    {
        Span<char> name = stackalloc char[AnimNameSize];
        F220 = 0;
        F250 = 0;
        F258 = 0;
        F264 = 0;
        F268 = 0;
        if (F248 > 0)
        {
            int number = Nlp!.TalkAnimNumber(F248, F210 != 0);
            LoadBodyAnimation(BodyAnimName(number, name));
            int frames = FC0[1] is { } second ? second.GetNumFrames() : FC0[0]!.GetNumFrames();
            int rest = F248 - frames;
            F248 = rest < 0 ? 0 : rest;
            return;
        }
        if (F2A4.Capacity != 0 && F2A4.Count != 0 && F2A4[0] is { } line)
        {
            int number;
            if (F210 != 0)
            {
                int step = Nlp!.Personality!.GetSpeechDelay();
                Span<int> sounds = stackalloc int[0x100];
                int count = EnbNlpTextSounds.Parse(line.Text, sounds, 0xFF);
                number = Nlp.TalkAnimNumber(count * step, true);
            }
            else
            {
                number = line.Number;
                if (line.Mood >= 0)
                    BinaryPrimitives.WriteInt32LittleEndian(AvatarData.Bytes.AsSpan(0x114 - 0xF8), line.Mood);
                F22C = 0f;
                F244 = 0;
            }
            LoadBodyAnimation(BodyAnimName(number, name));
            if (FBC is not null && (FC0[0] is not null || FC0[1] is not null))
            {
                FBC.ClearKeys();
                BuildSpeechKeys(line.Text);
                if (!LoadFacialKeys(BodyAnimName(number, name)))
                    BuildBlinkKeys();
                ApplyHeadMorph();
            }
            for (int i = 0; F2A4.Capacity != 0 && i < F2A4.Count; i++)
            {
                if (ReferenceEquals(F2A4[i], line))
                {
                    F2A4.Erase(i, i + 1);
                    break;
                }
            }
        }
        if ((F2A4.Capacity == 0 || F2A4.Count == 0 || F2A4[0] is null) && F248 == 0)
            F208 = 0;
    }

    /// <summary>007829B0(name) (thiscall RET 4): the INI document of the name (IniDocumentCtorFromFile 009C7EB0 through
    /// PTR_00BC77DC); not loaded (009C7B10) -&gt; false. The frames of +0xC4 (vt+0x10) when set, else of +0xC0, neither
    /// -&gt; false; below 3 -&gt; false. Else 00988610(+0xBC, 1, 0, +0x240), (2, 0, 0); the mood m = 0 (EBX, kept from
    /// section to section); for i = 0, 1, ... while the section "Index-%04d" (00B9D354, SnprintfToBuffer 0x40) exists
    /// (FindIniSectionByName): f = Frame (00B9D34C, ConfigGetInteger, -1); 0 &lt; f &lt; frames - 1: an entry Mood
    /// (00B9D344; 009C8FD0) -&gt; m = 009CB2E0(Mood, 0, 00B9CD4C); b = 009CB2E0(Brow 00B9D33C, -1, 00B9CD60) not
    /// negative -&gt; +0x240 = b + m * 5 and (1, f, it); e = 009CB2E0(Eye 00B9D338, -1, 00B9CD78) not negative -&gt; (2,
    /// f, e). Then +0x240 = +0x114 * 5, (1, frames - 1, it), (2, frames - 1, 0); true. The document destroyed on every
    /// exit.</summary>
    public bool LoadFacialKeys(ReadOnlySpan<char> name)
    {
        using var ini = new EnbIniClass();
        ini.LoadFile(EnbGameFiles.Factory, name.ToString()); // the files are asked for by a string
        if (!ini.IsLoaded) return false;
        int frames;
        if (FC0[1] is { } second) frames = second.GetNumFrames();
        else if (FC0[0] is { } first) frames = first.GetNumFrames();
        else return false;
        if (frames < 3) return false;
        var morph = FBC!;
        morph.AddKey(1, 0, F240);
        morph.AddKey(2, 0, 0);
        int mood = 0;
        Span<byte> section = stackalloc byte[0x40];
        "Index-"u8.CopyTo(section);
        for (int i = 0; ; i++)
        {
            Utf8Formatter.TryFormat(i, section[6..0x3F], out int digits, new StandardFormat('D', 4));
            var text = section[..(6 + digits)];
            if (ini.FindSection(text) is null) break;
            int frame = ini.GetInt(text, "Frame"u8, -1);
            if (frame <= 0 || frame >= frames - 1) continue;
            if (ini.FindEntry(text, "Mood"u8) is not null)
                mood = ini.GetEnum(text, "Mood"u8, 0, MoodNames);
            int brow = ini.GetEnum(text, "Brow"u8, -1, BrowNames);
            if (brow >= 0)
            {
                int value = brow + mood * 5;
                F240 = value;
                morph.AddKey(1, frame, value);
            }
            int eye = ini.GetEnum(text, "Eye"u8, -1, EyeNames);
            if (eye >= 0)
                morph.AddKey(2, frame, eye);
        }
        int k = AvatarData.ReadInt32(0x114 - 0xF8) * 5;
        F240 = k;
        morph.AddKey(1, frames - 1, k);
        morph.AddKey(2, frames - 1, 0);
        return true;
    }

    /// <summary>00B9CD4C: "Mormal" (sic) 00B9CE0C, "Angry", "Happy", "Puzzled".</summary>
    private static readonly byte[][] MoodNames = ["Mormal"u8.ToArray(), "Angry"u8.ToArray(), "Happy"u8.ToArray(), "Puzzled"u8.ToArray()];
    /// <summary>00B9CD60: "Open1", "Close1", "Open2", "Close2", "Wink".</summary>
    private static readonly byte[][] BrowNames = ["Open1"u8.ToArray(), "Close1"u8.ToArray(), "Open2"u8.ToArray(), "Close2"u8.ToArray(), "Wink"u8.ToArray()];
    /// <summary>00B9CD78: "Straight", "Left", "Fullleft", "Right", "Fullright".</summary>
    private static readonly byte[][] EyeNames = ["Straight"u8.ToArray(), "Left"u8.ToArray(), "Fullleft"u8.ToArray(), "Right"u8.ToArray(), "Fullright"u8.ToArray()];

    /// <summary>007826A0 (fastcall): +0x220 = 0, +0x22C = 0, +0x244 = 0, +0x238 = 0; +0x20C not 2: 0 -&gt; 1, else
    /// +0x215 = 1. The tag: +0x2F8 bit 2 -&gt; "walk_backward" (00B9D310); else +0x2F4 set -&gt; "run_forward"
    /// (00B9D300), else "walk_forward" (00B9D2F0); n = 0078F640(+0xF4, tag); SnprintfToBuffer(0x20, "%s.ABANIM%02d-%02d"
    /// 00B9D28C, [+0x110] of 00B9CD28, the signed byte +0x118, n) to 007831C0; +0xBC set and +0xC0 or +0xC4 set:
    /// 009886B0(+0xBC), 00782CA0, 00782FF0("" 00BDA908), 00783470.</summary>
    public void StartLocomotion()
    {
        F220 = 0;
        F22C = 0f;
        F244 = 0;
        F238 = 0;
        if (F20C != 2)
        {
            if (F20C == 0) F20C = 1;
            else F215 = 1;
        }
        ReadOnlySpan<byte> tag = (F2F8 & 2) != 0 ? "walk_backward\0"u8 : F2F4 != 0 ? "run_forward\0"u8 : "walk_forward\0"u8;
        LoadSkeletonAnimation(Nlp!.GetBodyAnimNumber(tag));
        BeginFace();
    }

    /// <summary>00782850 (fastcall): +0x220 = 0; +0x210 1 -&gt; the tag "sit_down" (00B9D32C) copied to a 0x10 stack
    /// buffer, +0x210 = 3; 2 -&gt; "stand_up" (00B9D320), +0x210 = 0; any other leaves the buffer unwritten (nothing in
    /// the call wrote it: 0, the empty tag). n = 0078F640(+0xF4, tag); the name and 007831C0 as 007826A0; +0xBC set and
    /// +0xC0 or +0xC4 set: 009886B0, 00782CA0, 00782FF0(""), 00783470. +0x208 = 0.</summary>
    public void SitOrStand()
    {
        F220 = 0;
        ReadOnlySpan<byte> tag = "\0"u8;
        if (F210 == 1)
        {
            tag = "sit_down\0"u8;
            F210 = 3;
        }
        else if (F210 == 2)
        {
            tag = "stand_up\0"u8;
            F210 = 0;
        }
        LoadSkeletonAnimation(Nlp!.GetBodyAnimNumber(tag));
        BeginFace();
        F208 = 0;
    }

    // 007826A0 / 00782850's name: SnprintfToBuffer(0x20, "%s.ABANIM%02d-%02d", the default skeleton [+0x110] of 00B9CD28
    // (never the AvatarData name, unlike 00781D10), +0x118, n) into a stack buffer handed to 007831C0.
    private protected void LoadSkeletonAnimation(int number)
    {
        var name = new NameOnStack(stackalloc char[0x20]);
        name.Add(DefaultSkeletons[AvatarData.ReadInt32(0x110 - 0xF8)]);
        name.Add(".ABANIM");
        name.Add(DataSByte(0x118), 2);
        name.Add("-");
        name.Add(number, 2);
        LoadBodyAnimation(name.Name);
    }
}
