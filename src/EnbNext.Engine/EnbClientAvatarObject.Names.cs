namespace EnbNext.Engine;

// The names retail makes in buffers on its stack while a person moves (SnprintfToBuffer, into 0x20 and 0xFF bytes): so does the port.
public partial class EnbClientAvatarObject
{
    /// <summary>How long the name of an animation of the body can be: the buffer of 00781D10.</summary>
    public const int AnimNameSize = 0xFF;

    // What goes past the buffer less its 0 is left out, as SnprintfToBuffer does it.
    private ref struct NameOnStack(Span<char> buffer)
    {
        private readonly Span<char> _to = buffer[..^1];
        private int _length;

        public readonly ReadOnlySpan<char> Name => _to[.._length];

        public void Add(scoped ReadOnlySpan<char> text)
        {
            text = text[..Math.Min(text.Length, _to.Length - _length)];
            text.CopyTo(_to[_length..]);
            _length += text.Length;
        }

        public void Add(scoped ReadOnlySpan<byte> latin)
        {
            for (int i = 0; i < latin.Length && _length < _to.Length; i++) _to[_length++] = (char)latin[i];
        }

        /// <summary>%0Nd of a signed value: the sign counts in the width.</summary>
        public void Add(int value, int width)
        {
            Span<char> digits = stackalloc char[16];
            int length = 0, sign = value < 0 ? 1 : 0;
            uint rest = value < 0 ? 0u - (uint)value : (uint)value;
            do digits[^++length] = (char)('0' + rest % 10); while ((rest /= 10) != 0);
            while (length + sign < width && length < 15) digits[^++length] = '0';
            if (sign != 0) digits[^++length] = '-';
            Add(digits[^length..]);
        }
    }

    // "%s%d" of a tag and one digit, with its 0.
    private static ReadOnlySpan<byte> Numbered(Span<byte> to, ReadOnlySpan<byte> tag, int digit)
    {
        tag.CopyTo(to);
        to[tag.Length] = (byte)('0' + digit);
        to[tag.Length + 1] = 0;
        return to[..(tag.Length + 2)];
    }
}
