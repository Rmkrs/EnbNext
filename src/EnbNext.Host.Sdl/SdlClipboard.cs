using System.Runtime.InteropServices;
using System.Text;
using EnbNext.Engine;
using static SDL.SDL3;

namespace EnbNext.Host.Sdl;

/// <summary>The system's clipboard for the ported client. What was read never becomes a string: SDL's copy and the one in the client's code page are cleared before their memory goes back.</summary>
internal sealed unsafe class SdlClipboard : IEnbClipboard
{
    /// <summary>Far more than any box takes.</summary>
    internal const int Most = 4096;

    public bool Read(EnbPasted to)
    {
        byte* text = Unsafe_SDL_GetClipboardText();
        if (text == null) return false;
        try { return Give(text, to); }
        finally
        {
            NativeMemory.Clear(text, (nuint)MemoryMarshal.CreateReadOnlySpanFromNullTerminated(text).Length);
            SDL_free(text);
        }
    }

    /// <summary>From UTF-8 with its 0.</summary>
    internal static bool Give(byte* text, EnbPasted to)
    {
        var from = MemoryMarshal.CreateReadOnlySpanFromNullTerminated(text);
        byte* bytes = (byte*)NativeMemory.AllocZeroed(Most);
        try
        {
            int count = 0;
            while (!from.IsEmpty && count < Most)
            {
                Rune.DecodeFromUtf8(from, out var sign, out int used);
                from = from[used..];
                if (sign.Value is '\n' or '\r' or '\t')
                {
                    if (sign.Value == '\r' && !from.IsEmpty && from[0] == '\n') from = from[1..];
                    bytes[count++] = sign.Value == '\t' ? (byte)'\t' : (byte)'\n';
                    continue;
                }

                if (sign.Value is >= 0x20 and not 0x7F and not 0xFFFD && EnbHostMessages.Ansi((uint)sign.Value) is not 0 and var one) bytes[count++] = one;
            }
            if (count == 0) return false;
            to(new ReadOnlySpan<byte>(bytes, count));
            return true;
        }
        finally
        {
            NativeMemory.Clear(bytes, Most);
            NativeMemory.Free(bytes);
        }
    }
}
