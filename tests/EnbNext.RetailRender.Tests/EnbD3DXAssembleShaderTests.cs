using System.Text;

namespace EnbNext.RetailRender.Tests;

/// <summary>The D3DX8 shader assembler, part 1: the context's stacks, the ID3DXBuffer, the error report 008EF5CE, the
/// debug comments 008F0320 / 008F03F6, the register checks 008F0167 / 008F01F5, the constant emitter 008F0277 and the
/// mask / swizzle parsers 008EFCA7 / 008EFD50; expectations worked from their asm.</summary>
public sealed class EnbD3DXAssembleShaderTests
{
    private static byte[] B(string s) => Encoding.Latin1.GetBytes(s);
    private static string S(byte[]? b) => b == null ? "<null>" : Encoding.Latin1.GetString(b);

    [Fact]
    public void Dword_stack_grows_by_sixteen_and_pops_last_first()
    {
        var s = new EnbD3DXDwordStack();
        for (uint i = 0; i < 17; i++) Assert.Equal(0, s.Push(i));
        Assert.Equal(17u, s.Count);
        Assert.Equal(32u, s.Capacity);
        Assert.Equal(0, s.Pop(out uint v));
        Assert.Equal(16u, v);
        var empty = new EnbD3DXDwordStack();
        Assert.Equal(EnbD3DXDwordStack.Fail, empty.Pop(out v));
        Assert.Equal(0u, v);
        Assert.Equal(EnbD3DXDwordStack.Fail, empty.TakeError());
        Assert.Equal(0, empty.TakeError());
    }

    [Fact]
    public void String_stack_keeps_copies_and_nulls()
    {
        var s = new EnbD3DXStringStack();
        var text = B("abc");
        s.Push(text);
        s.Push(null);
        text[0] = (byte)'z';
        Assert.Equal(0, s.Pop(out var top));
        Assert.Null(top);
        s.Pop(out top);
        Assert.Equal("abc", S(top));
    }

    [Fact]
    public void Buffer_counts_references_and_answers_its_interfaces()
    {
        var b = new EnbD3DXBuffer();
        Assert.Equal(1, b.References);
        Assert.Equal(0, b.Init(12));
        Assert.Equal(12, b.GetBufferSize());
        Assert.Equal(12, b.GetBufferPointer()!.Length);
        Assert.Equal(0, b.QueryInterface(EnbD3DXBuffer.IidBuffer, out var same));
        Assert.Same(b, same);
        Assert.Equal(2, b.References);
        Assert.Equal(EnbD3DXBuffer.NoInterface, b.QueryInterface(Guid.Empty, out same));
        Assert.Null(same);
        Assert.Equal(1, b.Release());
        Assert.Equal(0, b.Release());
        Assert.Null(b.GetBufferPointer());
    }

    [Fact]
    public void Error_report_names_file_and_last_line()
    {
        var c = new EnbD3DXAssemblerContext();
        Assert.Same(c, EnbD3DXAssemblerContext.Current);
        B("shader.vsh").CopyTo(c.FileName);
        c.ReportError("invalid mask '%s'", B("xx"));
        c.Errors.Pop(out var line);
        Assert.Equal("shader.vsh(1) : (Assembly Error) invalid mask 'xx'", S(line));
        Assert.Equal(1u, c.ErrorFlag);
        Assert.Equal(1u, c.ErrorCount);
        Assert.Equal((uint)line!.Length + 1, c.ErrorLength);
        c.LastLine = 7;
        c.ReportError("Internal assembler error! %d", 3);
        c.Errors.Pop(out line);
        Assert.Equal("shader.vsh(7) : (Assembly Error) Internal assembler error! 3", S(line));
        c.ReportError(new string('m', 400));
        c.Errors.Pop(out line);
        Assert.Equal(255, line!.Length);
        c.Dispose();
    }

    [Fact]
    public void Source_comment_is_text_tagged_dwords()
    {
        var c = new EnbD3DXAssemblerContext { DebugInfo = 1, Source = B("vs.1.1\n"), SourceStart = 0, SourceEnd = 7 };
        c.EmitSourceComment();
        // 7 bytes: (7 + 3) << 14 = 0x28000 & 0xFFFF0000 = 0x20000, + 0x10000 = 0x30000 | 0xFFFE
        Assert.Equal(new uint[] { 0x3FFFE, 0x54584554, 0x312E7376, 0x000A312E }, c.Tokens.Items![..(int)c.Tokens.Count]);
        Assert.Equal(16u, c.TokenBytes);
        var off = new EnbD3DXAssemblerContext { Source = B("abcd") , SourceEnd = 4 };
        off.EmitSourceComment();
        Assert.Equal(0u, off.Tokens.Count);
    }

    [Fact]
    public void File_and_line_comments_follow_changes()
    {
        var c = new EnbD3DXAssemblerContext { DebugInfo = 1, Line = 3 };
        B("a.vsh").CopyTo(c.FileName);
        c.EmitFileAndLine();
        // "a.vsh\0" = 6 bytes: (6 + 3) << 14 & 0xFFFF0000 = 0x20000, + 0x10000 -> 0x3FFFE
        Assert.Equal(new uint[] { 0x3FFFE, 0x454C4946, 0x73762E61, 0x00000068, 0x2FFFE, 0x454E494C, 3 },
            c.Tokens.Items![..(int)c.Tokens.Count]);
        Assert.Equal(0x1Cu, c.TokenBytes);
        Assert.Equal(3u, c.LastLine);
        c.EmitFileAndLine();
        Assert.Equal(7u, c.Tokens.Count);
        c.Line = 4;
        c.EmitFileAndLine();
        Assert.Equal(10u, c.Tokens.Count);
        var quiet = new EnbD3DXAssemblerContext { Line = 9 };
        quiet.EmitFileAndLine();
        Assert.Equal(0u, quiet.Tokens.Count);
        Assert.Equal(9u, quiet.LastLine);
    }

    [Fact]
    public void Register_checks_by_shader_kind()
    {
        var vs = new EnbD3DXAssemblerContext();
        vs.CheckDestination(0x00000000);
        vs.CheckDestination(0x60000000);
        Assert.Equal(0u, vs.ErrorCount);
        vs.CheckDestination(0x10000000);
        vs.CheckDestination(0x01000000);
        vs.CheckSource(0x40000000);
        Assert.Equal(3u, vs.ErrorCount);
        vs.Errors.Pop(out var e3);
        vs.Errors.Pop(out var e2);
        vs.Errors.Pop(out var e1);
        Assert.EndsWith("invalid destination register", S(e1));
        Assert.EndsWith("source modifiers are not allowed on destination registers", S(e2));
        Assert.EndsWith("invalid source register", S(e3));

        var ps = new EnbD3DXAssemblerContext { PixelShader = 1 };
        ps.CheckDestination(0x000F0000);
        ps.CheckDestination(0x30070000);
        ps.CheckSource(0x10E40000);
        ps.CheckSource(0x00FF0000);
        Assert.Equal(0u, ps.ErrorCount);
        ps.CheckDestination(0x00030000);
        ps.CheckSource(0x00000000);
        ps.Errors.Pop(out var p2);
        ps.Errors.Pop(out var p1);
        Assert.EndsWith("invalid write mask", S(p1));
        Assert.EndsWith("invalid swizzle", S(p2));
    }

    [Fact]
    public void Constants_go_to_their_own_stack()
    {
        var vs = new EnbD3DXAssemblerContext();
        vs.EmitConstant(0x20001005, [1, 2, 3, 4]);
        Assert.Equal(new uint[] { 0x82000005, 1, 2, 3, 4 }, vs.Constants.Items![..(int)vs.Constants.Count]);
        Assert.Equal(0x14u, vs.ConstantBytes);
        var ps = new EnbD3DXAssemblerContext { PixelShader = 1 };
        ps.EmitConstant(0x20000002, [5, 6, 7, 8]);
        Assert.Equal(new uint[] { 0x51, 0x200F0002, 5, 6, 7, 8 }, ps.Constants.Items![..(int)ps.Constants.Count]);
        Assert.Equal(0x18u, ps.ConstantBytes);
        ps.EmitConstant(0x20002002, [0, 0, 0, 0]);
        ps.EmitConstant(0x10000002, [0, 0, 0, 0]);
        Assert.Equal(2u, ps.ErrorCount);
    }

    [Fact]
    public void Masks_need_rising_components()
    {
        var c = new EnbD3DXAssemblerContext();
        Assert.Equal(0xF0000u, c.ParseMask(null));
        Assert.Equal(0xF0000u, c.ParseMask(B("")));
        Assert.Equal(0x10000u, c.ParseMask(B("x")));
        Assert.Equal(0xB0000u, c.ParseMask(B("xyw")));
        Assert.Equal(0x60000u, c.ParseMask(B("gb")));
        Assert.Equal(0x80000u, c.ParseMask(B("a")));
        Assert.Equal(0u, c.ErrorCount);
        Assert.Equal(0u, c.ParseMask(B("yx")));
        Assert.Equal(0u, c.ParseMask(B("xx")));
        Assert.Equal(0u, c.ParseMask(B("q")));
        Assert.Equal(3u, c.ErrorCount);
        c.Errors.Pop(out var last);
        Assert.EndsWith("invalid mask 'q'", S(last));
    }

    [Fact]
    public void Swizzles_repeat_their_last_component()
    {
        var c = new EnbD3DXAssemblerContext();
        Assert.Equal(0xE40000u, c.ParseSwizzle(null));
        Assert.Equal(0xE40000u, c.ParseSwizzle(B("xyzw")));
        Assert.Equal(0x000000u, c.ParseSwizzle(B("x")));
        Assert.Equal(0xFF0000u, c.ParseSwizzle(B("w")));
        Assert.Equal(0xF40000u, c.ParseSwizzle(B("xyw")));   // x, y, w, w
        Assert.Equal(0x1B0000u, c.ParseSwizzle(B("abgr")));
        Assert.Equal(0u, c.ErrorCount);
        Assert.Equal(0u, c.ParseSwizzle(B("xyzwx")));
        Assert.Equal(0u, c.ParseSwizzle(B("xq")));
        Assert.Equal(2u, c.ErrorCount);
        c.Errors.Pop(out var last);
        Assert.EndsWith("invalid swizzle 'xq'", S(last));
    }
}
