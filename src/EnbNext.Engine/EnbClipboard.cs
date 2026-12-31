namespace EnbNext.Engine;

/// <summary>What a pasted text is given to. The bytes are there only until it is back: whoever needs them longer copies them, a password into a block that is cleared.</summary>
public delegate void EnbPasted(ReadOnlySpan<byte> text);

/// <summary>The clipboard, for a box that the player pastes into. client.exe has none; Next's login takes a name or a password from it (a password manager), and that stays.</summary>
public interface IEnbClipboard
{
    /// <summary>The text of it, in the code page of the client; of what is no letter only a line end (one \n) and a tab; false: there is none.</summary>
    bool Read(EnbPasted to);
}

/// <summary>The one of the host; null: none.</summary>
public static class EnbClipboard
{
    public static IEnbClipboard? Host;

    /// <summary>Ctrl+V or Shift+Insert, pressed. Whoever has the keyboard asks this before the key can be anything else; without a clipboard it is a key as in retail. Its repeats never come (EnbWin32Input.cs).</summary>
    public static bool IsPaste(in EnbInputEvent e) => Host is not null && (e.Flags & 0x1000) == 0 && IsPaste(e.Key, e.Flags);

    internal static bool IsPaste(int key, int flags) => key == 0x56 ? (flags & 0x600) == 0x200 : key == 0x2D && (flags & 0x700) == 0x100;

    /// <summary>The text letter by letter, as if it was typed; the box takes what it takes. A line end is one space between two words, and nothing at the ends: a pasted text never sends itself. With <paramref name="lines"/> it stays one. The marks of a text program become those of the keyboard.</summary>
    internal static void Read(Action<byte> letter, bool lines = false) => Host?.Read(text =>
    {
        bool ended = false;
        byte last = 0;
        void Put(byte one)
        {
            if (ended && last is not (0 or (byte)' ') && one != ' ') letter((byte)' ');
            ended = false;
            letter(last = one);
        }

        foreach (byte one in text)
        {
            switch (one)
            {
                case (byte)'\n' when !lines: ended = true; break;
                case (byte)'\t' or 0xA0: Put((byte)' '); break;
                case 0x82 or 0x91 or 0x92: Put((byte)'\''); break;
                case 0x84 or 0x93 or 0x94: Put((byte)'"'); break;
                case 0x96 or 0x97: Put((byte)'-'); break;
                case 0x85:
                    for (int i = 0; i < 3; i++) Put((byte)'.');
                    break;
                default: Put(one); break;
            }
        }
    });
}
