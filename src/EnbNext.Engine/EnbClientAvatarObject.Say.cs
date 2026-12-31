using System.Runtime.InteropServices;
using EnbNext.RetailRender;

namespace EnbNext.Engine;

public unsafe partial class EnbClientAvatarObject
{
    /// <summary>00784B80(entries, size, keep) (thiscall RET 0xC): what a packet has the person say. Not while he turns or walks (+0x2F8, +0x308). Without an NLP (+0xF4) reported (0xA90, 0xA91). The stream
    /// +0xE8 gets the entries (004C44E0), they are carried out (<see cref="WalkCommands"/> 00784700), and he speaks (+0x208 = 1). <paramref name="keep"/>: +0x214, and +0x24C = -1.</summary>
    public void Say(byte* entries, int size, bool keep)
    {
        if (F2F8 != 0 || F308 != 0f) return;
        if (Nlp is null)
        {
            EnbRetailReport.ReportAssertionFailure(0x00B9D42C, AvatarFile, 0xA90);
            EnbRetailReport.LogErrorMessage(0x00B9D364, 0x00BDA908, AvatarFile, 0xA91, 0x00B9D414, 0);
            return;
        }
        FE8.Set(entries, size);
        WalkCommands();
        F214 = keep ? (byte)1 : (byte)0;
        if (keep) F24C = -1;
        F220 = 0;
        F208 = 1;
    }

    /// <summary>00781760(text) (thiscall, RET 4): the text as entries in the stream +0xE8, with an end. Without an NLP (+0xF4) nothing.</summary>
    public void ReadLine(byte* text)
    {
        if (Nlp is not { } nlp) return;
        FE8.Clear();
        byte[] line = new ReadOnlySpan<byte>(text, MemoryMarshal.CreateReadOnlySpanFromNullTerminated(text).Length + 1).ToArray();
        ref int mood = ref MemoryMarshal.Cast<byte, int>(AvatarData.Bytes.AsSpan(0x114 - 0xF8, 4))[0];
        nlp.ParseText(line, line.Length - 1, ref mood, FE8);
        FE8.End();
    }
}
