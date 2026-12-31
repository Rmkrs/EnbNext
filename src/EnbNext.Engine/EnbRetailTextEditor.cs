namespace EnbNext.Engine;

/// <summary>Retail0084AA10/0084AAD0 bounded editor; OS text translation is a host boundary.</summary>
public enum EnbRetailEditorCharacterClass { Printable, Digits, Letters }

public sealed class EnbRetailTextEditor(int maxLength, bool multiline = false) : IDisposable
{
    private char[] _buffer = new char[checked(maxLength + 2)];
    private string? _text = "";
    private int _length;
    private int _capacity = maxLength;
    private int _caret;
    public int MaxLength
    {
        get => _capacity;
        set
        {
            if (value == _capacity) return;
            ArgumentOutOfRangeException.ThrowIfNegative(value);
            string retained = Text;
            _buffer = new char[checked(value + 2)]; _capacity = value;
            Text = retained;
        }
    }
    public bool Multiline { get; } = multiline;
    public EnbRetailEditorCharacterClass CharacterClass { get; set; }
    public bool InsertMode { get; set; } = true;
    private bool focused;
    public bool IsFocused
    {
        get=>focused;
        set { focused=value; }
    }
    public bool Entered { get; set; }
    public string Text
    {
        get => _text ??= new string(_buffer, 0, StringLength(0));
        set
        {
            Array.Clear(_buffer);
            int terminator = value.IndexOf('\0');
            _length = Math.Min(terminator < 0 ? value.Length : terminator, MaxLength);
            value.AsSpan(0, _length).CopyTo(_buffer);
            _caret = _length; _text = value[.._length]; Entered = true;
        }
    }
    public int CaretIndex { get => _caret; set => _caret = Math.Clamp(value, 0, _length); }
    private int StringLength(int start)
    {
        int end = start;
        while (end < _buffer.Length && _buffer[end] != '\0') end++;
        return end - start;
    }
    private void Changed() { _text = null; Entered = true; }
    public void Dispose() => IsFocused = false;

    public bool Key(ushort key, ushort modifiers = 0, char translated = '\0')
    {
        if ((modifiers & 0x1000) != 0) return false;
        switch (key)
        {
            case 0x23: _caret = _length; return true;
            case 0x24: _caret = 0; return true;
            case 0x25:
                if (_caret > 0) do { _caret--; } while ((modifiers & 0x200) != 0 && _caret > 0 && !Space(_buffer[_caret]));
                return true;
            case 0x27:
                if (_caret < _length) do { _caret++; } while ((modifiers & 0x200) != 0 && _caret < _length && !Space(_buffer[_caret]));
                return true;
            case 0x2d: InsertMode = !InsertMode; return true;
            case 8:
            case 0x2e:
                if (key == 8 || _caret == _length)
                { if (_caret == 0) return true; _caret--; }
                Array.Copy(_buffer, _caret + 1, _buffer, _caret, StringLength(_caret));
                _length--; Changed(); return true;
            case 1 or 2 or 9 or 12 or 16 or 17 or 18 or 19 or 20 or 27 or 33 or 34 or 38 or 40 or 44:
            case >= 0x70 and <= 0x7b:
            case 0x90 or 0x91: return false;
        }
        if ((modifiers & 0x700) != 0 && (modifiers & 0x100) == 0) return false;
        if (key == 13)
        { if (!Multiline) return false; translated = '\n'; }
        else
        {
            if (translated is < ' ' or > '~') return false; //0084AAD0: C-locale print before class.
            if (CharacterClass == EnbRetailEditorCharacterClass.Digits && !char.IsAsciiDigit(translated)) return false;
            if (CharacterClass == EnbRetailEditorCharacterClass.Letters && !char.IsAsciiLetter(translated)) return false;
        }
        if (_length == MaxLength) return true;
        if (InsertMode)
        {
            Array.Copy(_buffer, _caret, _buffer, _caret + 1, StringLength(_caret) + 1);
            _length++;
        }
        else if (_caret == _length) { _buffer[_caret + 1] = '\0'; _length++; }
        _buffer[_caret++] = translated; Changed(); return true;
    }
    private static bool Space(char c) => c is ' ' or '\t' or '\n' or '\r' or '\v' or '\f';
}
