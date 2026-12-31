using System.Buffers.Binary;
using EnbNext.Assets;
using System.Text;

namespace EnbNext.RetailRender;

/// <summary>The D3DX8 assembler's DWORD stack (0x10 bytes: +0 items, +4 count, +8 capacity, +0xC sticky error):
/// 008FB2C6 constructor, 008FB2D6 destructor, 008FB2E4 push (grows by 0x10 entries), 008FB352 pop, 008FB386 take the
/// error.</summary>
public sealed class EnbD3DXDwordStack
{
    public const int OutOfMemory = unchecked((int)0x8007000E), Fail = unchecked((int)0x80004005);

    /// <summary>+0 the items.</summary>
    public uint[]? Items;
    /// <summary>+4 the count.</summary>
    public uint Count;
    /// <summary>+8 the capacity.</summary>
    public uint Capacity;
    /// <summary>+0xC the sticky error.</summary>
    public int Error;

    /// <summary>008FB2E4: at capacity a new block of capacity + 0x10 entries takes the items; then the value is stored.</summary>
    public int Push(uint value)
    {
        if (Count == Capacity)
        {
            var grown = new uint[Capacity + 0x10];
            if (Items != null) Array.Copy(Items, grown, Count);
            Capacity += 0x10;
            Items = grown;
        }
        Items![Count] = value;
        Count++;
        return 0;
    }

    /// <summary>008FB352: empty gives 0 and E_FAIL (also kept as the error); else the last item.</summary>
    public int Pop(out uint value)
    {
        if (Count == 0)
        {
            value = 0;
            Error = Fail;
            return Fail;
        }
        Count--;
        value = Items![Count];
        return 0;
    }

    /// <summary>008FB386: the error, then 0.</summary>
    public int TakeError()
    {
        int e = Error;
        Error = 0;
        return e;
    }
}

/// <summary>The D3DX8 assembler's string stack (0x10 bytes, as the DWORD stack, of owned C strings): 008FB38E
/// constructor, 008FB39E destructor, 008FB3CF push (a copy; null stays null), 008FB47E pop, 008FB4B2 take the error.
/// Strings are their bytes without the terminating 0.</summary>
public sealed class EnbD3DXStringStack
{
    public byte[]?[]? Items;
    public uint Count;
    public uint Capacity;
    public int Error;

    /// <summary>008FB3CF.</summary>
    public int Push(byte[]? text)
    {
        if (Count == Capacity)
        {
            var grown = new byte[]?[Capacity + 0x10];
            if (Items != null) Array.Copy(Items, grown, Count);
            Capacity += 0x10;
            Items = grown;
        }
        Items![Count] = text == null ? null : (byte[])text.Clone();
        Count++;
        return 0;
    }

    /// <summary>008FB47E.</summary>
    public int Pop(out byte[]? text)
    {
        if (Count == 0)
        {
            text = null;
            Error = EnbD3DXDwordStack.Fail;
            return EnbD3DXDwordStack.Fail;
        }
        Count--;
        text = Items![Count];
        return 0;
    }

    /// <summary>008FB4B2.</summary>
    public int TakeError()
    {
        int e = Error;
        Error = 0;
        return e;
    }
}

/// <summary>ID3DXBuffer as D3DX8 makes it (0x10 bytes, vtable 00B0EF20): 008FB722 constructor (+4 references 1),
/// 008FB4CF Init(size) (+8 size, +0xC the block; E_OUTOFMEMORY when it cannot), 008FB696 QueryInterface (IUnknown or
/// ID3DXBuffer), 008FB4F5 AddRef, 008FB6DD Release (at 0: 008FB4BA frees the block), 008FB502 GetBufferPointer,
/// 008FB50C GetBufferSize.</summary>
public sealed class EnbD3DXBuffer
{
    public static readonly Guid IidUnknown = new("00000000-0000-0000-C000-000000000046");
    public static readonly Guid IidBuffer = new("932E6A7E-C68E-45DD-A7BF-53D19C86DB1F");
    public const int NoInterface = unchecked((int)0x80004002);

    /// <summary>+4 the reference count.</summary>
    public int References = 1;
    /// <summary>+8 the size.</summary>
    public int Size;
    /// <summary>+0xC the block.</summary>
    public byte[]? Data;

    /// <summary>008FB4CF.</summary>
    public int Init(int size)
    {
        Size = size;
        Data = new byte[size];
        return 0;
    }

    /// <summary>008FB696.</summary>
    public int QueryInterface(Guid iid, out EnbD3DXBuffer? result)
    {
        result = null;
        if (iid != IidUnknown && iid != IidBuffer) return NoInterface;
        result = this;
        AddRef();
        return 0;
    }

    /// <summary>008FB4F5.</summary>
    public int AddRef() => ++References;

    /// <summary>008FB6DD.</summary>
    public int Release()
    {
        int before = References;
        References = before - 1;
        if (before == 1) Data = null;
        return References;
    }

    /// <summary>008FB502.</summary>
    public byte[]? GetBufferPointer() => Data;

    /// <summary>008FB50C.</summary>
    public int GetBufferSize() => Size;
}

/// <summary>The C runtime's character classes as the statically linked CRT has them: the classic table _pctype
/// (PTR_DAT_00BCFF48 = 00BCFF52), indexed by the character as the caller passes it (the assembler passes a signed char,
/// so bytes 0x80..0xFF read the 0x100 bytes below the table), and __mb_cur_max DAT_00BD0154 (1: the table path). The
/// 0x306 bytes 00BCFE52..00BD0158 are read at run time from the installed client.exe (sha256 checked).</summary>
public sealed class EnbCrtCType
{
    public const uint ReadVa = 0x00BCFE52, TableVa = 0x00BCFF52, MbCurMaxVa = 0x00BD0154;
    private const int ReadLength = 0x306;
    private const string ReadSha256 = "cda06c8240eb9574896ce8fb70d288b58a32e197d614ffdb9a1c4498599a755f";

    private readonly byte[] _bytes;

    private EnbCrtCType(byte[] bytes) { _bytes = bytes; }

    private static EnbCrtCType? s_installed;

    /// <summary>The table read at run time from the installed client.exe (EnbInstalledAssetLocator).</summary>
    public static EnbCrtCType Installed => LazyInitializer.EnsureInitialized(ref s_installed, static () => Load(
        EnbInstalledAssetLocator.TryLocate()?.ClientExecutablePath
        ?? throw new InvalidOperationException("00A26358: no installed client.exe to read the CRT ctype table 00BCFF52 from")));

    /// <summary>The 0x306 bytes at 00BCFE52 of the client executable, checked against their sha256 from the trace.</summary>
    public static EnbCrtCType Load(string clientExecutablePath)
    {
        byte[] bytes = EnbClientImage.Read(clientExecutablePath, ReadVa, ReadLength, ReadSha256, "the CRT ctype table");
        // __mb_cur_max 00BD0154 lies in the hashed bytes: it is 1 (the C locale's), so 00A26358 always takes the _pctype
        // lookup, never the multibyte TestMultibyteCharacterClassMask path.
        return new EnbCrtCType(bytes);
    }

    /// <summary>_pctype[c]: the word at 00BCFF52 + 2 * c, c from -128 to 255.</summary>
    public ushort Entry(int c)
    {
        return BinaryPrimitives.ReadUInt16LittleEndian(_bytes.AsSpan((int)(TableVa - ReadVa) + 2 * c));
    }

    /// <summary>00A26358 isspace: the low byte &amp; 8.</summary>
    public bool IsSpace(int c) => (Entry(c) & 0xFF & 8) != 0;
    /// <summary>00A26285 isalpha: &amp; 0x103.</summary>
    public bool IsAlpha(int c) => (Entry(c) & 0x103) != 0;
    /// <summary>00A263A8 isalnum: &amp; 0x107.</summary>
    public bool IsAlnum(int c) => (Entry(c) & 0x107) != 0;
    /// <summary>00A26303 isdigit: the low byte &amp; 4.</summary>
    public bool IsDigit(int c) => (Entry(c) & 0xFF & 4) != 0;
    /// <summary>00A263D6 isprint: &amp; 0x157.</summary>
    public bool IsPrint(int c) => (Entry(c) & 0x157) != 0;

    /// <summary>00A27762 atoi (00A276D7): spaces skipped (the byte as unsigned), one '-' or '+', then digits as
    /// value * 10 + digit (int, wrapping), negated after a '-'. The text is a C string from the index.</summary>
    public int Atoi(ReadOnlySpan<byte> text, int at)
    {
        static byte B(ReadOnlySpan<byte> text, int k) => k < text.Length ? text[k] : (byte)0;
        while (IsSpace(B(text, at))) at++;
        uint first = B(text, at);
        int p = at + 1;
        uint c = first;
        if (first == 0x2D || first == 0x2B)
        {
            c = B(text, p);
            p = at + 2;
        }
        int value = 0;
        while (IsDigit((int)c))
        {
            value = unchecked((int)(c - 0x30) + value * 10);
            c = B(text, p);
            p++;
        }
        if (first == 0x2D) value = unchecked(-value);
        return value;
    }
}

/// <summary>The D3DX8 shader assembler's context (008EF492 / 008EF532; DAT_00BFA570 holds the current one): +0 a
/// string stack, six DWORD stacks +0x10..+0x60 (+0x50 the constant tokens, +0x60 the instruction tokens), +0x70 the
/// error lines, +0x80 the error flag, +0x84 / +0x88 the byte counts of +0x50 / +0x60, +0x8C the error count, +0x90 the
/// error text length, +0x94 pixel shader, +0x98 debug info (flags &amp; 1), +0x9C the version token, +0xA0..+0xAC the
/// source (start, two cursors, end), +0x1B8 the line, +0x1BC the file name (0x100 bytes), +0x2BC the last line and
/// +0x2C0 the last file name put in the debug comments (0x104 bytes, to the context's end at +0x3C4).</summary>
public sealed class EnbD3DXAssemblerContext
{
    /// <summary>DAT_00BFA570.</summary>
    [ThreadStatic] public static EnbD3DXAssemblerContext? Current;

    public readonly EnbD3DXStringStack Strings = new();                               // +0x00
    public readonly EnbD3DXDwordStack[] Stacks = [new(), new(), new(), new(), new(), new()]; // +0x10..+0x60
    public EnbD3DXDwordStack Constants => Stacks[4];                                   // +0x50
    public EnbD3DXDwordStack Tokens => Stacks[5];                                      // +0x60
    public readonly EnbD3DXStringStack Errors = new();                                 // +0x70
    public uint ErrorFlag;          // +0x80
    public uint ConstantBytes;      // +0x84
    public uint TokenBytes;         // +0x88
    public uint ErrorCount;         // +0x8C
    public uint ErrorLength;        // +0x90
    public uint PixelShader;        // +0x94
    public uint DebugInfo;          // +0x98
    public uint Version;            // +0x9C
    public byte[] Source = [];
    public int SourceStart;         // +0xA0, an offset into Source
    public int LineStart;           // +0xA4: the current line's start
    public int Cursor;              // +0xA8: the lexer's cursor
    public int SourceEnd;           // +0xAC
    public readonly byte[] TokenText = new byte[0x100]; // +0xB0: the last name or number, a C string
    public uint Opcode;             // +0x1B0: 008EF66A's opcode
    public uint Modifiers;          // +0x1B4: 008EF66A's result modifiers
    public uint Line;               // +0x1B8
    /// <summary>+0x1BC..+0x3C4 as one block: retail copies a file name into +0x1BC unbounded (008F15CE's strcpy, 008F054E's
    /// #line copy), so a name of 0x100 bytes or more runs on into the last line at +0x2BC and the last file name at +0x2C0,
    /// and the C string read at +0x1BC runs on the same way; a copy past +0x3C4 leaves the context (the index fault).</summary>
    public readonly byte[] NameBlock = new byte[0x208];
    public Span<byte> FileName => NameBlock;                 // +0x1BC
    public uint LastLine                                     // +0x2BC
    {
        get => BinaryPrimitives.ReadUInt32LittleEndian(NameBlock.AsSpan(0x100));
        set => BinaryPrimitives.WriteUInt32LittleEndian(NameBlock.AsSpan(0x100), value);
    }
    public Span<byte> LastFileName => NameBlock.AsSpan(0x104); // +0x2C0

    /// <summary>008EF492: the stacks empty, +0x80..+0x90 zero, and DAT_00BFA570 = this.</summary>
    public EnbD3DXAssemblerContext()
    {
        Current = this;
    }

    /// <summary>008EF532: the stacks freed (nothing to do for .NET arrays).</summary>
    public void Dispose()
    {
        if (ReferenceEquals(Current, this)) Current = null;
    }

    /// <summary>008EF5CE(context, format, ...): the message _vsnprintf'd into 0x100 bytes (byte 0xFF cleared); then
    /// _snprintf "%s(%d) : (Assembly Error) %s" (00B0CDE8) of the file name, the last line +0x2BC (1 when 0) and the
    /// message, into 0x100 bytes (byte 0xFF cleared); pushed on +0x70; +0x8C + 1; +0x90 + its length + 1; +0x80 = 1.</summary>
    public void ReportError(string format, params object[] args)
    {
        byte[] message = Bounded(Format(Encoding.Latin1.GetBytes(format), args), 0x100);
        uint line = LastLine;
        if (line == 0) line++;
        byte[] text = Bounded(Format("%s(%d) : (Assembly Error) %s"u8.ToArray(), [CString(FileName), (int)line, message]), 0x100);
        Errors.Push(text);
        ErrorCount++;
        ErrorLength += (uint)text.Length + 1;
        ErrorFlag = 1;
    }

    // _vsnprintf / _snprintf into n bytes, then byte n - 1 cleared: at most n - 1 characters (the result is cut at the
    // first 0 as the C string it is).
    private static byte[] Bounded(byte[] text, int n)
    {
        int end = Math.Min(text.Length, n - 1);
        int zero = Array.IndexOf(text, (byte)0, 0, end);
        return text[..(zero < 0 ? end : zero)];
    }

    internal static byte[] CString(ReadOnlySpan<byte> buffer)
    {
        int zero = buffer.IndexOf((byte)0);
        return buffer[..(zero < 0 ? buffer.Length : zero)].ToArray();
    }

    internal static byte[] CString(byte[] buffer)
    {
        int zero = Array.IndexOf(buffer, (byte)0);
        return buffer[..(zero < 0 ? buffer.Length : zero)];
    }

    // The C formatting the assembler's messages use: %s (a C string: byte[] or string), %d and %%, the only conversions in
    // 008EF5CE's format strings. Any other character after '%' is written as itself, as the MSVC _output state table does
    // with a character that is no conversion.
    internal static byte[] Format(byte[] format, object[] args)
    {
        // Both callers give the C runtime 0x100 bytes (008EF5CE) and it writes no more.
        Span<byte> o = stackalloc byte[0x100];
        int length = 0;
        void Put(ReadOnlySpan<byte> s, Span<byte> o)
        {
            int n = Math.Min(s.Length, o.Length - length);
            s[..n].CopyTo(o[length..]);
            length += n;
        }
        int a = 0;
        for (int i = 0; i < format.Length; i++)
        {
            byte c = format[i];
            if (c != (byte)'%') { Put(format.AsSpan(i, 1), o); continue; }
            i++;
            if (i >= format.Length) break;
            switch ((char)format[i])
            {
                case '%': Put("%"u8, o); break;
                case 's':
                    Put(args[a++] is byte[] b ? b : Encoding.Latin1.GetBytes((string)args[a - 1]), o);
                    break;
                case 'd': Put(Encoding.ASCII.GetBytes(Convert.ToInt32(args[a++]).ToString(System.Globalization.CultureInfo.InvariantCulture)), o); break;
                default: Put(format.AsSpan(i, 1), o); break;
            }
        }
        return o[..length].ToArray();
    }

    // A D3D comment token: ((bytes + 3) << 14 &amp; 0xFFFF0000) + 0x10000, masked 0x7FFF0000, | 0xFFFE.
    private static uint CommentToken(uint bytes) => unchecked((((bytes + 3) << 14) & 0xFFFF0000) + 0x10000) & 0x7FFF0000 | 0xFFFE;

    // Little-endian dwords of the bytes, the last one zero-padded, each pushed on +0x60 with +0x88 + 4; returns what is
    // left in the length variable (0, or the partial count).
    private uint PushBytes(byte[] bytes, int at, uint length, out uint left)
    {
        uint n = length;
        if (n >= 4)
        {
            for (uint k = n >> 2; k != 0; k--)
            {
                Tokens.Push(BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(at)));
                TokenBytes += 4;
                at += 4;
                n -= 4;
            }
        }
        left = n;
        if (n != 0)
        {
            Span<byte> last = stackalloc byte[4];
            last.Clear();
            bytes.AsSpan(at, (int)n).CopyTo(last);
            Tokens.Push(BinaryPrimitives.ReadUInt32LittleEndian(last));
            TokenBytes += 4;
        }
        return n;
    }

    /// <summary>008F0320: with debug info, the whole source as a comment: the comment token, 'TEXT' 0x54584554 (+0x88
    /// + 8), its bytes as dwords; a trailing 0 when the length variable reads 4 after (never: the asm's dead branch).</summary>
    public void EmitSourceComment()
    {
        if (DebugInfo == 0) return;
        uint length = unchecked((uint)(SourceEnd - SourceStart));
        Tokens.Push(CommentToken(length));
        Tokens.Push(0x54584554);
        TokenBytes += 8;
        uint variable = length;
        if (length >= 4)
        {
            PushBytes(Source, SourceStart, length, out uint left);
            variable = left;
        }
        else if (length != 0)
        {
            PushBytes(Source, SourceStart, length, out _);
        }
        if (variable == 4)
        {
            Tokens.Push(0);
            TokenBytes += 4;
        }
    }

    /// <summary>008F03F6: with debug info, a changed file name (strcmp of +0x2C0 and +0x1BC) is put as a 'FILE'
    /// 0x454C4946 comment of its bytes with the 0 (+0x88 + 8, + 4 per dword) and copied to +0x2C0; a changed line as
    /// 0x2FFFE, 'LINE' 0x454E494C, the line (+0x88 + 0xC); then +0x2BC = +0x1B8.</summary>
    public void EmitFileAndLine()
    {
        if (DebugInfo != 0)
        {
            byte[] current = CString(FileName);
            if (!CString(LastFileName).AsSpan().SequenceEqual(current))
            {
                uint length = (uint)current.Length + 1;
                Tokens.Push(CommentToken(length));
                Tokens.Push(0x454C4946);
                TokenBytes += 8;
                var withZero = new byte[length];
                current.CopyTo(withZero, 0);
                PushBytes(withZero, 0, length, out _);
                withZero.CopyTo(LastFileName); // strcpy to +0x2C0
            }
            if (LastLine == Line) return;
            Tokens.Push(0x2FFFE);
            Tokens.Push(0x454E494C);
            Tokens.Push(Line);
            TokenBytes += 0xC;
        }
        LastLine = Line;
    }

    /// <summary>008F0167: a destination register: source modifiers (0x0F000000) are an error; a vertex shader takes
    /// register types 0, 3, 4, 5, 6 (0x70000000); a pixel shader types 0 and 3 with write mask 0x70000, 0x80000 or
    /// 0xF0000.</summary>
    public void CheckDestination(uint token)
    {
        string message;
        if ((token & 0x0F000000) == 0)
        {
            uint type = token & 0x70000000;
            if (PixelShader == 0)
            {
                if (type == 0 || type == 0x30000000 || type == 0x40000000 || type == 0x50000000 || type == 0x60000000) return;
                message = "invalid destination register";
            }
            else if (type == 0 || type == 0x30000000)
            {
                uint mask = token & 0xF0000;
                if (mask == 0x70000 || mask == 0x80000 || mask == 0xF0000) return;
                message = "invalid write mask";
            }
            else message = "invalid destination register";
        }
        else message = "source modifiers are not allowed on destination registers";
        ReportError(message);
        ErrorFlag = 1;
    }

    /// <summary>008F01F5: a source register: types 0..3 (0x70000000); a pixel shader also wants swizzle 0xE4 or 0xFF.</summary>
    public void CheckSource(uint token)
    {
        uint type = token & 0x70000000;
        string message;
        if (PixelShader == 0)
        {
            if (type == 0 || type == 0x10000000 || type == 0x20000000 || type == 0x30000000) return;
            message = "invalid source register";
        }
        else if (type == 0 || type == 0x10000000 || type == 0x20000000 || type == 0x30000000)
        {
            if ((token & 0xFF0000) == 0xE40000 || (token & 0xFF0000) == 0xFF0000) return;
            message = "invalid swizzle";
        }
        else message = "invalid source register";
        ReportError(message);
        ErrorFlag = 1;
    }

    /// <summary>008F0277: a constant definition: a constant register (type 0x20000000) without relative addressing
    /// (0x2000). Vertex shader: +0x84 + 0x14, token reg &amp; 0xFFF | 0x82000000; pixel shader: +0x84 + 0x18, 0x51
    /// (def) then reg | 0xF0000; then the four value dwords, all on +0x50. Else "invalid constant".</summary>
    public void EmitConstant(uint register, uint[] values)
    {
        if ((register & 0x70000000) == 0x20000000 && (register & 0x2000) == 0)
        {
            uint token;
            if (PixelShader == 0)
            {
                ConstantBytes += 0x14;
                token = register & 0xFFF | 0x82000000;
            }
            else
            {
                ConstantBytes += 0x18;
                Constants.Push(0x51);
                token = register | 0xF0000;
            }
            Constants.Push(token);
            Constants.Push(values[0]);
            Constants.Push(values[1]);
            Constants.Push(values[2]);
            Constants.Push(values[3]);
        }
        else
        {
            ReportError("invalid constant");
            ErrorFlag = 1;
        }
    }

    // r / x -> 0, g / y -> 1, b / z -> 2, a / w -> 3, else -1.
    private static int Component(byte c) => c switch
    {
        (byte)'x' or (byte)'r' => 0,
        (byte)'y' or (byte)'g' => 1,
        (byte)'z' or (byte)'b' => 2,
        (byte)'w' or (byte)'a' => 3,
        _ => -1,
    };

    /// <summary>008EFCA7: a write mask (absent or empty: 0xF0000): each letter ORs 0x10000 &lt;&lt; component; after the
    /// first, a component not above the previous one (unsigned) or an unknown letter reports "invalid mask '%s'" (the
    /// whole text) and gives 0.</summary>
    public uint ParseMask(byte[]? text)
    {
        if (text == null || text.Length == 0 || text[0] == 0) return 0xF0000;
        uint mask = 0;
        uint previous = 0;
        for (int i = 0; i < text.Length && text[i] != 0; i++)
        {
            int c = Component(text[i]);
            if (c < 0) return MaskError(text);
            mask |= 0x10000u << c;
            if (i != 0 && (uint)c <= previous) return MaskError(text);
            previous = (uint)c;
        }
        return mask;
    }

    private uint MaskError(byte[] text)
    {
        ReportError("invalid mask '%s'", CString(text));
        ErrorFlag = 1;
        return 0;
    }

    /// <summary>008EFD50: a swizzle (absent or empty: 0xE40000): four 2-bit components at bits 16..23, a short text
    /// repeating its last; an unknown letter, or text left after four, reports "invalid swizzle '%s'" (the whole text)
    /// and gives 0.</summary>
    public uint ParseSwizzle(byte[]? text)
    {
        if (text == null || text.Length == 0 || text[0] == 0) return 0xE40000;
        uint swizzle = 0;
        int component = 0;
        int at = 0;
        byte At(int k) => k < text.Length ? text[k] : (byte)0;
        for (int shift = 0x10; shift < 0x18; shift += 2)
        {
            byte c = At(at);
            if (c != 0)
            {
                int v = Component(c);
                if (v < 0) return SwizzleError(text);
                component = v;
                at++;
            }
            swizzle |= (uint)component << shift;
        }
        if (At(at) != 0) return SwizzleError(text);
        return swizzle;
    }

    private uint SwizzleError(byte[] text)
    {
        ReportError("invalid swizzle '%s'", CString(text));
        ErrorFlag = 1;
        return 0;
    }

    // 008EF5CE's caller-side compare: repe cmpsb of n bytes (the literal with its 0).
    private static bool Same(byte[] a, int at, ReadOnlySpan<byte> literalWithZero)
    {
        for (int i = 0; i < literalWithZero.Length; i++)
        {
            byte x = at + i < a.Length ? a[at + i] : (byte)0;
            if (x != literalWithZero[i]) return false;
        }
        return true;
    }

    private void SetTokenText(int from, int to)
    {
        uint n = unchecked((uint)(to - from));
        if (n > 0xFF) n = 0xFF;
        Array.Copy(Source, from, TokenText, 0, (int)n);
        TokenText[n] = 0;
    }

    /// <summary>008F054E: the assembler's lexer (yylex). At +0xA8 past +0xAC: -1, at it: +0xA8 + 1 and 0x10C (the end).
    /// A newline counts +0x1B8 and sets +0xA4 (the line start); isspace (00A26358, of the signed char) is skipped; ';'
    /// and "//" skip to the newline. '#' at the line start: a line longer than 5 that starts "#line" takes the number
    /// (00A27762 - 1 into +0x1B8) and the quoted file name ("\" as "") into +0x1BC, else "preprocessor directives are
    /// not supported."; a '#' elsewhere is a character. isalpha (00A26285) starts a name of isalnum (00A263A8) or '_'
    /// into +0xB0 (at most 0xFF bytes): "vs" 0x101, "ps" 0x102, "def" 0x103, else 008EF66A. isdigit (00A26303) starts a
    /// number 0x10A into +0xB0; with a version +0x9C, '.' and 'e' make it 0x10B (as '+' / '-' after an 'e' always), and
    /// a trailing 'f' is taken (0x10B). Any other character is its own token (the signed char).</summary>
    public int Lex()
    {
        var ct = EnbCrtCType.Installed;
        byte[] s = Source;
        for (;;)
        {
            int at = Cursor;
            if (SourceEnd <= at)
            {
                if (at == SourceEnd)
                {
                    Cursor = at + 1;
                    return 0x10C;
                }
                return -1;
            }
            int c = (sbyte)s[at];
            if (c == '\n')
            {
                Line++;
                Cursor = at + 1;
                LineStart = at + 1;
                continue;
            }
            if (ct.IsSpace(c))
            {
                Cursor++;
                continue;
            }
            if (c == '#')
            {
                int start = Cursor;
                if (start == LineStart)
                {
                    int p = start;
                    do
                    {
                        p++;
                        Cursor = p;
                        if (SourceEnd <= p) break;
                    } while (s[p] != (byte)'\n');
                    if (5 < p - start && Same(s, start, "#line"u8))
                    {
                        LineDirective(ct, start, p);
                        continue;
                    }
                    ReportError("preprocessor directives are not supported.");
                    continue;
                }
            }
            else if (c == ';' || (c == '/' && Cursor + 1 < SourceEnd && s[Cursor + 1] == (byte)'/'))
            {
                Cursor++;
                int p = Cursor;
                while (p < SourceEnd && s[p] != (byte)'\n')
                {
                    p++;
                    Cursor = p;
                }
                continue;
            }
            return Token(ct, c);
        }
    }

    // 008F054E from 008F079A: a name, a number or the character.
    private int Token(EnbCrtCType ct, int c)
    {
        byte[] s = Source;
        if (ct.IsAlpha(c))
        {
            int start = Cursor;
            Cursor = start + 1;
            while (Cursor < SourceEnd && (ct.IsAlnum((sbyte)s[Cursor]) || s[Cursor] == (byte)'_')) Cursor++;
            SetTokenText(start, Cursor);
            if (Same(TokenText, 0, "vs\0"u8)) return 0x101;
            if (Same(TokenText, 0, "ps\0"u8)) return 0x102;
            if (Same(TokenText, 0, "def\0"u8)) return 0x103;
            return unchecked((int)LookupOpcode());
        }
        if (!ct.IsDigit(c))
        {
            Cursor++;
            return c;
        }
        int number = Cursor;
        Cursor = number + 1;
        int token = 0x10A;
        while (Cursor < SourceEnd)
        {
            int d = (sbyte)s[Cursor];
            if (!ct.IsDigit(d))
            {
                if (Version == 0 || (d != '.' && d != 'e'))
                {
                    if ((d != '+' && d != '-') || s[Cursor - 1] != (byte)'e') break;
                }
                token = 0x10B;
            }
            Cursor++;
        }
        SetTokenText(number, Cursor);
        if (Version == 0) return token;
        if (SourceEnd <= Cursor) return token;
        if (s[Cursor] != (byte)'f') return token;
        Cursor++;
        return 0x10B;
    }

    // 008F054E's "#line" branch (008F0620..008F0766): start is the '#', end the line's end (+0xA8).
    private void LineDirective(EnbCrtCType ct, int start, int end)
    {
        byte[] s = Source;
        int l8 = start;
        if (start < end)
        {
            do
            {
                if (ct.IsSpace((sbyte)s[l8])) break;
                l8++;
            } while (l8 < Cursor);
        }
        while (l8 < Cursor && ct.IsSpace((sbyte)s[l8])) l8++;
        int number = l8;
        while (l8 < Cursor && !ct.IsSpace((sbyte)s[l8])) l8++;
        int limit = Cursor;
        int open = l8;
        while (open < limit && s[open] != 0x22) open++;
        int close = open;
        if (open < limit)
        {
            do
            {
                close++;
                if (limit <= close) break;
            } while (s[close] != 0x22);
        }
        uint numberLength = unchecked((uint)(l8 - number));
        if (numberLength > 0xFF) numberLength = 0xFF;
        uint nameLength = unchecked((uint)(close - open));
        if (nameLength > 0xFF) nameLength = 0xFF;
        if (numberLength != 0)
        {
            var digits = new byte[numberLength + 1];
            Array.Copy(s, number, digits, 0, (int)numberLength);
            Line = unchecked((uint)(ct.Atoi(digits, 0) - 1));
        }
        if (nameLength > 1)
        {
            int o = 0;
            int p = open + 1;
            while (p < close)
            {
                byte b = s[p];
                int next = p + 1;
                FileName[o] = b; // unbounded: past +0x2BC it runs on into the last line and last file name
                if (b == 0x5C && next < close && s[next] == 0x5C) next = p + 2;
                o++;
                p = next;
            }
            FileName[o] = 0;
        }
    }

    // 008EF66A's opcode strings in the asm's compare order: both shader kinds, then the pixel shader's, then the
    // vertex shader's; each with its token (0x104..0x108: the operand count class) and opcode (into +0x1B0).
    private static readonly (string Name, int Kind, uint Token, uint Opcode)[] Opcodes =
    [
        ("nop", 0, 0x104, 0x00), ("mov", 0, 0x106, 0x01), ("add", 0, 0x107, 0x02), ("sub", 0, 0x107, 0x03),
        ("mad", 0, 0x108, 0x04), ("mul", 0, 0x107, 0x05), ("dp3", 0, 0x107, 0x08), ("dp4", 0, 0x107, 0x09),
        ("lrp", 1, 0x108, 0x12), ("cnd", 1, 0x108, 0x50), ("texcoord", 1, 0x105, 0x40), ("texkill", 1, 0x105, 0x41),
        ("tex", 1, 0x105, 0x42), ("texbem", 1, 0x106, 0x43), ("texbeml", 1, 0x106, 0x44), ("texreg2ar", 1, 0x106, 0x45),
        ("texreg2gb", 1, 0x106, 0x46), ("texm3x2pad", 1, 0x106, 0x47), ("texm3x2tex", 1, 0x106, 0x48),
        ("texm3x3pad", 1, 0x106, 0x49), ("texm3x3tex", 1, 0x106, 0x4A), ("texm3x3diff", 1, 0x106, 0x4B),
        ("texm3x3spec", 1, 0x107, 0x4C), ("texm3x3vspec", 1, 0x106, 0x4D), ("texm3x2depth", 1, 0x106, 0x60),
        ("texbrdf", 1, 0x107, 0x61), ("texdp3", 1, 0x106, 0x62), ("texreg2rgb", 1, 0x106, 0x63),
        ("rcp", 2, 0x106, 0x06), ("rsq", 2, 0x106, 0x07), ("min", 2, 0x107, 0x0A), ("max", 2, 0x107, 0x0B),
        ("slt", 2, 0x107, 0x0C), ("sge", 2, 0x107, 0x0D), ("exp", 2, 0x106, 0x0E), ("log", 2, 0x106, 0x0F),
        ("lit", 2, 0x106, 0x10), ("dst", 2, 0x107, 0x11), ("frc", 2, 0x106, 0x13), ("m4x4", 2, 0x107, 0x14),
        ("m4x3", 2, 0x107, 0x15), ("m3x4", 2, 0x107, 0x16), ("m3x3", 2, 0x107, 0x17), ("m3x2", 2, 0x107, 0x18),
        ("expp", 2, 0x106, 0x4E), ("logp", 2, 0x106, 0x4F),
    ];

    // 008EF66A's result shifts: "x8" 3, "x4" 2, "x2" 1, "d2" 0xF, "d4" 0xE, "d8" 0xD (&lt;&lt; 24), in compare order.
    private static readonly (string Name, uint Bits)[] Shifts =
    [
        ("x8", 0x3000000), ("x4", 0x2000000), ("x2", 0x1000000), ("d2", 0xF000000), ("d4", 0xE000000), ("d8", 0xD000000),
    ];

    /// <summary>008EF66A: +0xB0 as name[_first[_second]] (the second runs to the end). A name over 15 bytes, or not an
    /// opcode of the shader kind +0x94, gives 0x109 (an identifier; +0x1B0 / +0x1B4 untouched). A first part needs a
    /// pixel shader and at most 15 bytes: a result shift, else (with no second part) it is taken as the second part. A
    /// second part needs a pixel shader, at most 15 bytes, and must be "sat" (0x100000). Then +0x1B0 = the opcode,
    /// +0x1B4 = the modifiers, and the opcode's token.</summary>
    public uint LookupOpcode()
    {
        byte[] t = TokenText;
        int n = 0;
        while (t[n] != 0 && t[n] != (byte)'_') n++;
        int first = -1, firstEnd = 0, second = -1, secondEnd = 0;
        if (t[n] != 0)
        {
            first = n + 1;
            int p = first;
            while (t[p] != 0 && t[p] != (byte)'_') p++;
            firstEnd = p;
            if (t[p] != 0)
            {
                second = p + 1;
                int q = second;
                while (t[q] != 0) q++;
                secondEnd = q;
            }
        }
        if ((uint)n > 0xF) return 0x109;
        string name = Encoding.Latin1.GetString(t, 0, n);
        int found = -1;
        for (int i = 0; i < Opcodes.Length && found < 0; i++)
        {
            var o = Opcodes[i];
            if (o.Kind == 1 && PixelShader == 0) continue;
            if (o.Kind == 2 && PixelShader != 0) continue;
            if (o.Name == name) found = i;
        }
        if (found < 0) return 0x109;
        uint token = Opcodes[found].Token, opcode = Opcodes[found].Opcode;
        uint modifiers = 0;
        if (first >= 0)
        {
            if (PixelShader == 0) return 0x109;
            if ((uint)(firstEnd - first) > 0xF) return 0x109;
            string part = Encoding.Latin1.GetString(t, first, firstEnd - first);
            int shift = Array.FindIndex(Shifts, x => x.Name == part);
            if (shift >= 0) modifiers = Shifts[shift].Bits;
            else
            {
                if (second >= 0) return 0x109;
                second = first;
                secondEnd = firstEnd;
            }
        }
        if (second >= 0)
        {
            if (PixelShader == 0) return 0x109;
            if ((uint)(secondEnd - second) > 0xF) return 0x109;
            if (Encoding.Latin1.GetString(t, second, secondEnd - second) != "sat") return 0x109;
            modifiers |= 0x100000;
        }
        Opcode = opcode;
        Modifiers = modifiers;
        return token;
    }

    /// <summary>008EFDF1(text, index, indexed): a register name. The letters (isalpha), then digits (isdigit); a pixel
    /// shader takes "_bias" (0x2000000) or "_bx2" / "_sgn" (0x4000000) at the end. Anything left is invalid. Not
    /// indexed: the number (00A27762 &amp; 0xFFF) and the letters cut there (a 0 written into the text, put back only on
    /// failure). Pixel shader: v0..7 (0x10000000), r0..7, c0..15 (0x20000000), t0..7 (0x30000000), each with the
    /// modifier. Vertex shader: oPos 0x40000000, oPts 0x40000002, oFog 0x40000001 (no digits), v0..15, r0..11, c any
    /// (0x20000000), a0 (0x30000000), oD0..1 (0x50000000), oT0..7 (0x60000000). Indexed ("c" without digits): a pixel
    /// shader wants index &amp; 0xFFF below 0x10 (modifier | index); the vertex shader the index; both | 0x20000000.
    /// Failure: "invalid register '%s'" (or '%s[%d]' / '%s[a0.x + %d]' when indexed, by index bit 0x2000, with index &amp;
    /// 0xFFF), +0x80 = 1, and 0.</summary>
    public uint ParseRegister(byte[] text, uint index, int indexed)
    {
        var ct = EnbCrtCType.Installed;
        byte At(int k) => k < text.Length ? text[k] : (byte)0;
        int letters = 0;
        while (At(letters) != 0)
        {
            if (!ct.IsAlpha((sbyte)At(letters))) break;
            letters++;
        }
        int rest = letters;
        if (At(letters) != 0)
        {
            while (ct.IsDigit((sbyte)At(rest)))
            {
                rest++;
                if (At(rest) == 0) break;
            }
        }
        bool hasRest = At(letters) != 0;
        uint modifier = 0;
        uint ps = PixelShader;
        if (ps != 0 && At(rest) == (byte)'_')
        {
            if (Same(text, rest, "_bias\0"u8))
            {
                modifier = 0x2000000;
                rest += 5;
            }
            else if (Same(text, rest, "_bx2\0"u8) || Same(text, rest, "_sgn\0"u8))
            {
                modifier = 0x4000000;
                rest += 4;
            }
        }
        uint edx = index;
        if (At(rest) != 0) return RegisterFailure(text, edx, indexed);
        if (indexed != 0)
        {
            bool c = Same(text, 0, "c\0"u8);
            if (ps != 0)
            {
                if (!c || hasRest || (edx & 0xFFF) >= 0x10) return RegisterFailure(text, edx, indexed);
                return (modifier | edx) | 0x20000000;
            }
            if (!c || hasRest) return RegisterFailure(text, edx, indexed);
            return index | 0x20000000;
        }
        edx = unchecked((uint)ct.Atoi(text, letters));
        byte saved = At(letters);
        if (letters < text.Length) text[letters] = 0;
        edx &= 0xFFF;
        if (ps != 0)
        {
            if (Same(text, 0, "v\0"u8) && hasRest)
            {
                if (edx < 8) return (modifier | edx) | 0x10000000;
            }
            else if (Same(text, 0, "r\0"u8) && hasRest)
            {
                if (edx < 8) return modifier | edx;
            }
            else if (Same(text, 0, "c\0"u8) && hasRest)
            {
                if (edx < 0x10) return (modifier | edx) | 0x20000000;
            }
            else if (Same(text, 0, "t\0"u8) && hasRest && edx < 8) return (modifier | edx) | 0x30000000;
        }
        else
        {
            if (Same(text, 0, "oPos\0"u8) && !hasRest) return 0x40000000;
            if (Same(text, 0, "oPts\0"u8) && !hasRest) return 0x40000002;
            if (Same(text, 0, "oFog\0"u8) && !hasRest) return 0x40000001;
            if (Same(text, 0, "v\0"u8) && hasRest)
            {
                if (edx < 0x10) return edx | 0x10000000;
            }
            else if (Same(text, 0, "r\0"u8) && hasRest)
            {
                if (edx < 0xC) return edx;
            }
            else if (Same(text, 0, "c\0"u8) && hasRest) return edx | 0x20000000;
            else if (Same(text, 0, "a\0"u8) && hasRest)
            {
                if (edx < 1) return edx | 0x30000000;
            }
            else if (Same(text, 0, "oD\0"u8) && hasRest)
            {
                if (edx < 2) return edx | 0x50000000;
            }
            else if (Same(text, 0, "oT\0"u8) && hasRest && edx < 8) return edx | 0x60000000;
        }
        if (letters < text.Length) text[letters] = saved;
        ReportError("invalid register '%s'", CString(text));
        ErrorFlag = 1;
        return 0;
    }

    // 008EFDF1 from 008F00F9.
    private uint RegisterFailure(byte[] text, uint index, int indexed)
    {
        if (indexed == 0) ReportError("invalid register '%s'", CString(text));
        else if ((index & 0x2000) != 0) ReportError("invalid register '%s[a0.x + %d]'", CString(text), (int)(index & 0xFFF));
        else ReportError("invalid register '%s[%d]'", CString(text), (int)(index & 0xFFF));
        ErrorFlag = 1;
        return 0;
    }

    // 008F1124's rule -> 008F096F argument (the jump table 008F150E: rules 1, 2 push 0, 1; rule 3 pushes EBP = 4; rules
    // 4..0x30 push rule + 1).
    private static int ActionOf(int rule) => rule switch { 1 => 0, 2 => 1, 3 => 4, _ => rule + 1 };

    /// <summary>008F1124: the byacc parser over 008F054E with the tables 00BB7B70.. (EnbD3DXGrammar): yyss 0x1F4 shorts
    /// (DAT_00BFA168, the limit 00BFA54E), yyvs (DAT_00BF9998), yychar DAT_00BFA560, yyerrflag DAT_00BFA564, yynerrs
    /// DAT_00BFA568, yylval DAT_00BFA550 (never written: 0), yyval DAT_00BFA554. Rules 1..0x30 call 008F096F; YYFINAL 3;
    /// "syntax error" / "yacc stack overflow" through 008EF5CE. 0 accepted, 1 not.</summary>
    public int Parse()
    {
        var g = EnbD3DXGrammar.Installed;
        const int Limit = 0x1F3; // (00BFA54E - 00BFA168) / 2
        var ss = new short[Limit + 1];
        var vs = new uint[Limit + 1];
        uint lval = 0;
        Nerrs = 0;
        int errflag = 0;
        int ssp = 0, vsp = 0;
        ss[0] = 0;
        int state = 0;
        int yychar = -1;
        for (;;)
        {
            int n = g.Defred(state);
            if (n == 0)
            {
                if (yychar < 0)
                {
                    yychar = Lex();
                    if (yychar < 0) yychar = 0;
                }
                n = g.Sindex(state);
                if (n != 0 && (n += yychar) >= 0 && n < 0x108 && g.Check(n) == yychar)
                {
                    if (ssp >= Limit) return Overflow();
                    state = g.Table(n);
                    ss[++ssp] = (short)state;
                    vs[++vsp] = lval;
                    yychar = -1;
                    if (errflag > 0) errflag--;
                    continue;
                }
                n = g.Rindex(state);
                if (!(n != 0 && (n += yychar) >= 0 && n < 0x108 && g.Check(n) == yychar))
                {
                    if (errflag == 0)
                    {
                        ReportError("syntax error");
                        Nerrs++;
                    }
                    if (errflag > 2)
                    {
                        if (yychar == 0) return 1;
                        yychar = -1;
                        continue;
                    }
                    errflag = 3;
                    int m;
                    for (;;)
                    {
                        m = g.Sindex(ss[ssp]);
                        if (m != 0 && (m += 0x100) >= 0 && m <= 0x107 && g.Check(m) == 0x100) break;
                        if (ssp <= 0) return 1;
                        ssp--;
                        vsp--;
                    }
                    if (ssp >= Limit) return Overflow();
                    state = g.Table(m);
                    ss[++ssp] = (short)state;
                    vs[++vsp] = lval;
                    continue;
                }
                n = g.Table(n);
            }
            // reduce by rule n
            int length = g.Len(n);
            uint yyval = vs[vsp + 1 - length];
            if (n - 1 >= 0 && n - 1 <= 0x2F) Action(ActionOf(n));
            ssp -= length;
            state = ss[ssp];
            vsp -= length;
            int lhs = g.Lhs(n);
            if (state == 0 && lhs == 0)
            {
                state = 3;
                ss[++ssp] = 3;
                vs[++vsp] = yyval;
                if (yychar < 0)
                {
                    yychar = Lex();
                    if (yychar < 0) yychar = 0;
                }
                if (yychar == 0) return 0;
                continue;
            }
            int k = g.Gindex(lhs);
            if (k != 0 && (k += state) >= 0 && k <= 0x107 && g.Check(k) == state) state = g.Table(k);
            else state = g.Dgoto(lhs);
            if (ssp >= Limit) return Overflow();
            ss[++ssp] = (short)state;
            vs[++vsp] = yyval;
        }
    }

    private int Overflow()
    {
        ReportError("yacc stack overflow");
        return 1;
    }

    /// <summary>DAT_00BFA568 yynerrs.</summary>
    public int Nerrs;

    private EnbD3DXDwordStack S10 => Stacks[0];
    private EnbD3DXDwordStack S20 => Stacks[1];
    private EnbD3DXDwordStack S30 => Stacks[2];
    private EnbD3DXDwordStack S40 => Stacks[3];

    private static byte[] Terminated(byte[]? text)
    {
        var b = new byte[(text?.Length ?? 0) + 1];
        text?.CopyTo(b, 0);
        return b;
    }

    /// <summary>008F096F(code): the grammar actions over the stacks (+0x10 numbers, +0x20 float bits, +0x30 registers,
    /// +0x40 opcode / modifiers, +0x60 tokens; +0 strings), from its asm (dispatch 008F10F6 / 008F107E); every code ends
    /// by taking the errors of +0, +0x10, +0x30, +0x60, +0x20 in turn, the first failing one reporting "Internal assembler
    /// error! %d" (0x351).</summary>
    public void Action(int code)
    {
        uint p, a, b, c, d;
        byte[]? text;
        switch (code)
        {
            case 4:
            case 5:
                S10.Pop(out a);
                S10.Pop(out p);
                if (((p | a) & 0xFFFFFF00) != 0)
                {
                    ReportError("invalid version");
                    break;
                }
                PixelShader = code == 5 ? 1u : 0u;
                Version = (p | (code == 5 ? 0xFFFFFF00u : 0xFFFFFE00u)) << 8 | a;
                break;
            case 10:
                S30.Pop(out p);
                S20.Pop(out d);
                S20.Pop(out c);
                S20.Pop(out b);
                S20.Pop(out a);
                EmitConstant(p, [a, b, c, d]);
                break;
            case 13:
                S40.Pop(out b);
                S40.Pop(out a);
                Tokens.Push(a);
                TokenBytes += 4;
                break;
            case 14:
                S30.Pop(out p);
                S40.Pop(out b);
                S40.Pop(out a);
                Tokens.Push(a);
                Tokens.Push(b | p);
                TokenBytes += 8;
                break;
            case 15:
                S30.Pop(out c);
                S30.Pop(out p);
                S40.Pop(out b);
                S40.Pop(out a);
                Tokens.Push(a);
                Tokens.Push(b | p);
                Tokens.Push(c);
                TokenBytes += 0xC;
                break;
            case 16:
                S30.Pop(out d);
                S30.Pop(out c);
                S30.Pop(out p);
                S40.Pop(out b);
                S40.Pop(out a);
                if (PixelShader == 0 && (a & 0xFFFF) == 3)
                {
                    a = a & 0xFFFF0002 | 2;
                    d ^= 0x1000000;
                }
                Tokens.Push(a);
                Tokens.Push(b | p);
                Tokens.Push(c);
                Tokens.Push(d);
                TokenBytes += 0x10;
                break;
            case 17:
            {
                S30.Pop(out uint e);
                S30.Pop(out d);
                S30.Pop(out c);
                S30.Pop(out p);
                S40.Pop(out b);
                S40.Pop(out a);
                Tokens.Push(a);
                Tokens.Push(b | p);
                Tokens.Push(c);
                Tokens.Push(d);
                Tokens.Push(e);
                TokenBytes += 0x14;
                break;
            }
            case 18:
                S30.Pop(out p);
                p |= 0xF0000;
                CheckDestination(p);
                S30.Push(p);
                break;
            case 19:
                Strings.Pop(out text);
                S30.Pop(out p);
                p = ParseMask(text) | p & 0xFFF0FFFF;
                CheckDestination(p);
                S30.Push(p);
                break;
            case 20:
                S30.Pop(out p);
                CheckSource(p);
                S30.Push(p);
                break;
            case 21:
                S30.Pop(out p);
                a = p & 0xF000000;
                if (a == 0) p = p & 0xF1FFFFFF | 0x1000000;
                else if (a == 0x2000000) p = p & 0xF3FFFFFF | 0x3000000;
                else if (a == 0x4000000) p = p & 0xF5FFFFFF | 0x5000000;
                CheckSource(p);
                S30.Push(p);
                break;
            case 22:
                S10.Pop(out _);
                S30.Pop(out p);
                if (PixelShader == 0) ReportError("complement not supported in vertex shaders");
                else if ((p & 0xF000000) != 0) ReportError("complement cannot be used with other modifiers");
                p = p & 0xF6FFFFFF | 0x6000000;
                CheckSource(p);
                S30.Push(p);
                break;
            case 23:
                S30.Pop(out p);
                S30.Push(p & 0xFFE4FFFF | 0xE40000);
                break;
            case 24:
                Strings.Pop(out text);
                S30.Pop(out p);
                S30.Push(ParseSwizzle(text) | p & 0xFF00FFFF);
                break;
            case 25:
                Strings.Pop(out text);
                S30.Push(ParseRegister(Terminated(text), 0, 0) | 0x80000000);
                break;
            case 26:
                Strings.Pop(out text);
                S30.Pop(out a);
                S30.Push(ParseRegister(Terminated(text), a, 1) | 0x80000000);
                break;
            case 27:
                S30.Pop(out a);
                if (PixelShader == 0)
                {
                    if (a != 0xB0000000) ReportError("illegal register in index expression");
                }
                else ReportError("syntax error");
                S30.Push(0x2000);
                break;
            case 28:
                S10.Pop(out a);
                S30.Push(a & 0xFFF);
                break;
            case 29:
                S30.Pop(out p);
                S30.Pop(out a);
                if (PixelShader == 0)
                {
                    if (a != 0xB0000000) ReportError("illegal register in index expression");
                    else if ((p & 0x2000) != 0) ReportError("a0.x can only appear once in an index expression");
                }
                else ReportError("syntax error");
                S30.Push(p | 0x2000);
                break;
            case 30:
                S10.Pop(out a);
                S30.Pop(out p);
                S30.Push(unchecked(((a + p) ^ p) & 0xFFF ^ p));
                break;
            case 31: case 33: case 35: case 37: case 39:
                S40.Push(Opcode);
                S40.Push(Modifiers);
                EmitFileAndLine();
                break;
            case 32: case 34: case 36: case 38: case 40:
                S40.Push(Opcode | 0x40000000);
                S40.Push(Modifiers);
                EmitFileAndLine();
                break;
            case 41:
            case 42:
                S10.Pop(out a);
                S20.Push(BitConverter.SingleToUInt32Bits((float)(double)a)); // FILD of the zero-extended qword, FSTP float
                break;
            case 43:
                S10.Pop(out a);
                S20.Push(BitConverter.SingleToUInt32Bits(-(float)(double)a)); // FILD, FCHS, FSTP float
                break;
            case 46:
                S20.Pop(out a);
                S20.Push(BitConverter.SingleToUInt32Bits(-BitConverter.UInt32BitsToSingle(a))); // FLD, FCHS, FSTP
                break;
            case 47:
                Strings.Push(CString(TokenText));
                break;
            case 48:
                S10.Push(unchecked((uint)EnbCrtCType.Installed.Atoi(TokenText, 0)));
                break;
            case 49:
                // 008F1007: sscanf 00A28059(+0xB0, "%f" 00B0D150, &[EBP-0x14]), its count unused, then [EBP-0x14] pushed.
                // [EBP-0x14] of 008F096F's frame is written by no other step of this rule: 0 when "%f" assigns nothing.
                {
                    uint f = 0;
                    if (EnbCrtFloatScan.Installed.ScanFloat(TokenText, out uint scanned) == 1) f = scanned;
                    S20.Push(f);
                }
                break;
        }
        if (Strings.TakeError() < 0 || S10.TakeError() < 0 || S30.TakeError() < 0 || Tokens.TakeError() < 0 || S20.TakeError() < 0)
            ReportError("Internal assembler error! %d", 0x351);
    }

    private const string AssemblerName = "D3DX8 Shader Assembler Version 0.91";

    /// <summary>008F15CE(source, length, file name, first line, flags, constants, shader, errors): the out slots cleared;
    /// no source or length: D3DERR_INVALIDCALL 0x8876086C. The source set (+0xA0..+0xAC), +0x1B8 = the first line (0: 1),
    /// +0x98 = flags &amp; 1; no file name: +0x1BC empty and the TEXT comment 008F0320, else the name copied. 008F1124
    /// (nonzero: +0x80 = 1). Without errors: a vertex shader's constants buffer (+0x84 bytes popped from +0x50 back to
    /// front) when asked; the shader buffer when asked (+0x88 + 0x30, a pixel shader + +0x84): the version +0x9C, the
    /// 0x9FFFE comment of the 36 bytes "D3DX8 Shader Assembler Version 0.91", the tokens of +0x60 (a pixel shader's
    /// constants of +0x50 before them), 0xFFFF; then unless flags &amp; 2, d3d8.dll (GetModuleHandleA, else LoadLibraryA)
    /// through the host seam: GetProcAddress "ValidateVertexShader" / "ValidatePixelShader" called on the shader (a
    /// failure: +0x80 = 1; its text, when errors are asked for, is pushed on +0x70 as it is). Errors asked for and any
    /// error lines: a buffer of +0x90 + 1 bytes, the lines in push order each ending '\n', then 0. Result 0x88760B59 with
    /// +0x80 set, else 0.</summary>
    public int AssembleCore(IEnbSystemModules modules, byte[]? source, int length, byte[]? fileName, uint firstLine, uint flags,
        EnbD3DXBufferSlot? constants, EnbD3DXBufferSlot? shader, EnbD3DXBufferSlot? errors)
    {
        if (constants != null) constants.Value = null;
        if (shader != null) shader.Value = null;
        if (errors != null) errors.Value = null;
        if (source == null || length == 0) return unchecked((int)0x8876086C);
        Source = source;
        SourceStart = 0;
        LineStart = 0;
        Cursor = 0;
        SourceEnd = length;
        Line = firstLine == 0 ? 1 : firstLine;
        DebugInfo = flags & 1;
        PixelShader = 0;
        Version = 0;
        if (fileName == null)
        {
            FileName[0] = 0;
            EmitSourceComment();
        }
        else
        {
            byte[] name = CString(fileName);
            // strcpy, unbounded (the +0x2BC / +0x2C0 it may run into are reset next).
            name.CopyTo(FileName);
            FileName[name.Length] = 0;
        }
        LastFileName[0] = 0;
        LastLine = 0;
        if (Parse() != 0) ErrorFlag = 1;
        if (ErrorFlag == 0)
        {
            if (constants != null && PixelShader == 0)
            {
                var buffer = new EnbD3DXBuffer();
                buffer.Init((int)ConstantBytes);
                byte[] data = buffer.GetBufferPointer()!;
                while (ConstantBytes != 0)
                {
                    ConstantBytes -= 4;
                    Constants.Pop(out uint v);
                    BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan((int)ConstantBytes), v);
                }
                constants.Value = buffer;
            }
            if (ErrorFlag == 0)
            {
                EnbD3DXBuffer? built = null;
                if (shader != null)
                {
                    int size = (int)TokenBytes + 0x30;
                    if (PixelShader != 0) size += (int)ConstantBytes;
                    built = new EnbD3DXBuffer();
                    built.Init(size);
                    byte[] data = built.GetBufferPointer()!;
                    BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(0), Version);
                    BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(4), 0x9FFFE);
                    Encoding.ASCII.GetBytes(AssemblerName).CopyTo(data, 8); // 36 bytes with the 0 (already clear)
                    BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(size - 4), 0xFFFF);
                    int at = size - 8;
                    while (TokenBytes != 0)
                    {
                        Tokens.Pop(out uint v);
                        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(at), v);
                        at -= 4;
                        TokenBytes -= 4;
                    }
                    if (PixelShader != 0)
                    {
                        while (ConstantBytes != 0)
                        {
                            Constants.Pop(out uint v);
                            BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(at), v);
                            at -= 4;
                            ConstantBytes -= 4;
                        }
                    }
                    shader.Value = built;
                }
                if (ErrorFlag == 0 && (flags & 2) == 0)
                {
                    nint module = modules.GetModuleHandle("d3d8.dll");
                    if (module == 0) module = modules.LoadLibrary("d3d8.dll");
                    if (module != 0)
                    {
                        bool returnErrors = errors != null;
                        var validate = modules.GetProcAddress(module, PixelShader == 0 ? "ValidateVertexShader" : "ValidatePixelShader");
                        int hr = 0;
                        byte[]? text = null;
                        if (validate != null)
                        {
                            // Without a shader buffer asked for, retail calls vt+0xC through the [EBP+0x14] argument slot,
                            // which then still holds the first-line argument, not an object: its fault is the null
                            // dereference here.
                            hr = validate(built!.GetBufferPointer()!, returnErrors, out byte[]? got);
                            if (returnErrors) text = got;
                        }
                        if (hr < 0) ErrorFlag = 1;
                        if (text != null)
                        {
                            byte[] line = CString(text);
                            Errors.Push(line);
                            ErrorCount++;
                            ErrorLength += (uint)line.Length + 1;
                        }
                    }
                }
            }
        }
        if (ErrorCount != 0 && errors != null)
        {
            var buffer = new EnbD3DXBuffer();
            buffer.Init((int)ErrorLength + 1);
            byte[] data = buffer.GetBufferPointer()!;
            data[ErrorLength] = 0;
            while (ErrorCount != 0)
            {
                Errors.Pop(out byte[]? line);
                line ??= [];
                uint n = (uint)line.Length + 1;
                Array.Copy(line, 0, data, (int)(ErrorLength - n), line.Length);
                data[ErrorLength - 1] = 10;
                ErrorLength -= n;
                ErrorCount--;
            }
            errors.Value = buffer;
        }
        return ErrorFlag != 0 ? unchecked((int)0x88760B59) : 0;
    }
}

/// <summary>An out pointer of D3DXAssembleShader (ID3DXBuffer**): null when the caller passes none.</summary>
public sealed class EnbD3DXBufferSlot
{
    public EnbD3DXBuffer? Value;
}

/// <summary>d3d8.dll's ValidateVertexShader(code, NULL, NULL, returnErrors, errors) / ValidatePixelShader(code, NULL,
/// returnErrors, errors) as 008F15CE calls them: an HRESULT, and the error text when asked for.</summary>
public delegate int EnbD3DXSystemValidator(byte[] function, bool returnErrors, out byte[]? errors);

/// <summary>The host's system modules as 008F15CE reaches them (GetModuleHandleA / LoadLibraryA / GetProcAddress of
/// d3d8.dll): d3d8.dll is the system Direct3D 8 runtime, not client.exe, so the host answers; a host without it gives 0 /
/// null and retail's own skip branch runs.</summary>
public interface IEnbSystemModules
{
    nint GetModuleHandle(string name);
    nint LoadLibrary(string name);
    EnbD3DXSystemValidator? GetProcAddress(nint module, string name);
}

/// <summary>The byacc tables of the D3DX8 assembler's grammar, read at run time from the installed client.exe (the 0x798
/// bytes 00BB7B70..00BB8308, sha256 checked): yylhs 00BB7B70, yylen 00BB7BD8, yydefred 00BB7C40, yydgoto 00BB7D04,
/// yysindex 00BB7D30, yyrindex 00BB7DF8, yygindex 00BB7EBC, yytable 00BB7EE8, yycheck 00BB80F8 (shorts; YYTABLESIZE
/// 0x107).</summary>
public sealed class EnbD3DXGrammar
{
    public const uint ReadVa = 0x00BB7B70;
    private const int ReadLength = 0x798;
    private const string ReadSha256 = "668417fde68110b5c00aeb6e195ca93e2b197bef68c733518bbf0cda0143a1ca";

    private readonly byte[] _bytes;

    private EnbD3DXGrammar(byte[] bytes) { _bytes = bytes; }

    private static EnbD3DXGrammar? s_installed;

    /// <summary>The tables read at run time from the installed client.exe (EnbInstalledAssetLocator).</summary>
    public static EnbD3DXGrammar Installed => LazyInitializer.EnsureInitialized(ref s_installed, static () => Load(
        EnbInstalledAssetLocator.TryLocate()?.ClientExecutablePath
        ?? throw new InvalidOperationException("008F1124: no installed client.exe to read the assembler grammar 00BB7B70 from")));

    /// <summary>The 0x798 bytes at 00BB7B70 of the client executable, checked against their sha256 from the trace.</summary>
    public static EnbD3DXGrammar Load(string clientExecutablePath)
    {
        byte[] bytes = EnbClientImage.Read(clientExecutablePath, ReadVa, ReadLength, ReadSha256, "the assembler grammar");
        return new EnbD3DXGrammar(bytes);
    }

    // The short at va + 2 * i, as the parser indexes it (no other bound than the read range).
    private int Short(uint va, int i) => BinaryPrimitives.ReadInt16LittleEndian(_bytes.AsSpan(checked((int)(va - ReadVa) + 2 * i)));

    public int Lhs(int rule) => Short(0x00BB7B70, rule);
    public int Len(int rule) => Short(0x00BB7BD8, rule);
    public int Defred(int state) => Short(0x00BB7C40, state);
    public int Dgoto(int symbol) => Short(0x00BB7D04, symbol);
    public int Sindex(int state) => Short(0x00BB7D30, state);
    public int Rindex(int state) => Short(0x00BB7DF8, state);
    public int Gindex(int symbol) => Short(0x00BB7EBC, symbol);
    public int Table(int i) => Short(0x00BB7EE8, i);
    public int Check(int i) => Short(0x00BB80F8, i);
}

/// <summary>D3DXAssembleShader as D3DX8 has it (008E89DB).</summary>
public static class EnbD3DXAssemble
{
    /// <summary>008E89DB(source, length, flags, constants, shader, errors): a context on the stack (008EF492), the
    /// slots cleared, 008F15CE(source, length, no file name, line 1, flags, ...); a failure's HRESULT, else 0; the
    /// context released (008EF532).</summary>
    public static int AssembleShader(IEnbSystemModules modules, byte[]? source, int length, uint flags,
        EnbD3DXBufferSlot? constants, EnbD3DXBufferSlot? shader, EnbD3DXBufferSlot? errors)
    {
        var context = new EnbD3DXAssemblerContext();
        try
        {
            if (constants != null) constants.Value = null;
            if (shader != null) shader.Value = null;
            if (errors != null) errors.Value = null;
            int hr = context.AssembleCore(modules, source, length, null, 1, flags, constants, shader, errors);
            return hr < 0 ? hr : 0;
        }
        finally
        {
            context.Dispose();
        }
    }
}
