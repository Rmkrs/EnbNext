using System.Text;

namespace EnbNext.RetailRender.Tests;

/// <summary>The D3DX8 shader assembler, part 2: the lexer 008F054E, the opcode lookup 008EF66A and the register parser
/// 008EFDF1, with the CRT character classes 00A26358 / 00A26285 / 00A263A8 / 00A26303 and atoi 00A27762 (the ctype
/// table read from the installed client.exe). Expectations worked from their asm (the opcode table by an emulation of
/// 008EF66A's asm over every string it compares).</summary>
public sealed class EnbD3DXLexerTests
{
    private static byte[] B(string s) => Encoding.Latin1.GetBytes(s);
    private static string S(byte[]? b) => b == null ? "<null>" : Encoding.Latin1.GetString(b);
    private static byte[] CStr(byte[] b) { int z = Array.IndexOf(b, (byte)0); return b[..(z < 0 ? b.Length : z)]; }
    private static string Text(EnbD3DXAssemblerContext c) => S(CStr(c.TokenText));

    private static EnbD3DXAssemblerContext Context(string source, uint version = 0, uint ps = 0)
    {
        byte[] s = B(source);
        return new EnbD3DXAssemblerContext { Source = s, SourceStart = 0, LineStart = 0, Cursor = 0, SourceEnd = s.Length, Line = 1, Version = version, PixelShader = ps };
    }

    [Fact]
    public void Crt_classes_and_atoi_follow_the_c_table()
    {
        var ct = EnbCrtCType.Installed;
        Assert.True(ct.IsSpace(' ') && ct.IsSpace('\t') && ct.IsSpace('\n') && ct.IsSpace('\r') && ct.IsSpace(0x0B) && ct.IsSpace(0x0C));
        Assert.False(ct.IsSpace('a') || ct.IsSpace(0));
        Assert.True(ct.IsAlpha('a') && ct.IsAlpha('Z'));
        Assert.False(ct.IsAlpha('_') || ct.IsAlpha('5'));
        Assert.True(ct.IsAlnum('5') && ct.IsAlnum('q'));
        Assert.False(ct.IsAlnum('.'));
        Assert.True(ct.IsDigit('0') && ct.IsDigit('9'));
        Assert.False(ct.IsDigit('a') || ct.IsDigit(0xE9));
        Assert.Equal(-12, ct.Atoi(B(" \t-12x"), 0));
        Assert.Equal(7, ct.Atoi(B("+7"), 0));
        Assert.Equal(0, ct.Atoi(B("x1"), 0));
        Assert.Equal(34, ct.Atoi(B("v34"), 1));
    }

    [Fact]
    public void Lexer_tokens_of_a_short_vertex_shader()
    {
        var c = Context("vs.1.1\n; note\nmov oPos, v0 // c\n  dp4 r0.x, c[a0.x + 4], v1\n#line 7 \"a\\\\b.vsh\"\nm4x4\n");
        var got = new List<string>();
        for (int i = 0; i < 64; i++)
        {
            int t = c.Lex();
            string lexeme = t is >= 0x101 and <= 0x10B ? ":" + Text(c) : "";
            if (t is >= 0x104 and <= 0x108) lexeme += "/" + c.Opcode;
            got.Add($"{t:X}{lexeme}@{c.Line}");
            if (t == -1) break;
        }
        Assert.Equal(new[]
        {
            "101:vs@1", "2E@1", "10A:1@1", "2E@1", "10A:1@1",
            "106:mov/1@3", "109:oPos@3", "2C@3", "109:v0@3",
            "107:dp4/9@4", "109:r0@4", "2E@4", "109:x@4", "2C@4", "109:c@4", "5B@4", "109:a0@4", "2E@4", "109:x@4", "2B@4",
            "10A:4@4", "5D@4", "2C@4", "109:v1@4",
            "107:m4x4/20@7",
            "10C@8", "FFFFFFFF@8",
        }, got);
        Assert.Equal("a\\b.vsh", S(CStr(c.FileName.ToArray())));
        Assert.Equal(0u, c.ErrorCount);
    }

    [Fact]
    public void Lexer_numbers_take_dots_exponents_and_f_after_the_version()
    {
        var before = Context("1.5e-3f 12 2f 3e+1");
        Assert.Equal(0x10A, before.Lex());
        Assert.Equal("1", Text(before));
        Assert.Equal('.', before.Lex());
        Assert.Equal(0x10A, before.Lex());
        Assert.Equal("5", Text(before));
        Assert.Equal(0x109, before.Lex()); // "e" is a name
        Assert.Equal('-', before.Lex());
        Assert.Equal(0x10A, before.Lex()); // "3", the 'f' left
        Assert.Equal(0x109, before.Lex()); // "f"
        Assert.Equal(0x10A, before.Lex());
        Assert.Equal(0x10A, before.Lex()); // "2"
        Assert.Equal("2", Text(before));
        Assert.Equal(0x109, before.Lex());
        Assert.Equal(0x10A, before.Lex()); // "3"
        Assert.Equal(0x109, before.Lex()); // "e"
        Assert.Equal('+', before.Lex());

        var after = Context("1.5e-3f 12 2f 3e+1", version: 0xFFFE0101);
        Assert.Equal(0x10B, after.Lex());
        Assert.Equal("1.5e-3", Text(after));
        Assert.Equal(0x10A, after.Lex());
        Assert.Equal("12", Text(after));
        Assert.Equal(0x10B, after.Lex());
        Assert.Equal("2", Text(after));
        Assert.Equal(0x10B, after.Lex());
        Assert.Equal("3e+1", Text(after));
        Assert.Equal(0x10C, after.Lex());
    }

    [Fact]
    public void Lexer_directives_other_than_line_are_errors_and_a_late_hash_is_a_character()
    {
        var c = Context("#if 1\n  # x");
        Assert.Equal('#', c.Lex());
        Assert.Equal(1u, c.ErrorCount);
        Assert.Equal(1u, c.ErrorFlag);
        Assert.Equal("(1) : (Assembly Error) preprocessor directives are not supported.", S(c.Errors.Items![0]));
        Assert.Equal(2u, c.Line);
        Assert.Equal(0x109, c.Lex());
        Assert.Equal(0x10C, c.Lex());

        var shortLine = Context("#line\n");
        Assert.Equal(0x10C, shortLine.Lex());
        Assert.Equal(1u, shortLine.ErrorCount);

        var high = Context("é");
        Assert.Equal(unchecked((sbyte)0xE9), high.Lex());
    }

    [Fact]
    public void Opcode_lookup_by_shader_kind()
    {
        static (uint, uint, uint) Look(string word, uint ps)
        {
            var c = new EnbD3DXAssemblerContext { PixelShader = ps, Opcode = 0xDEAD, Modifiers = 0xBEEF };
            byte[] w = Encoding.Latin1.GetBytes(word);
            w.CopyTo(c.TokenText, 0);
            c.TokenText[w.Length] = 0;
            uint t = c.LookupOpcode();
            return (t, c.Opcode, c.Modifiers);
        }
        var both = new (string, uint, uint)[]
        {
            ("nop", 0x104, 0), ("mov", 0x106, 1), ("add", 0x107, 2), ("sub", 0x107, 3), ("mad", 0x108, 4), ("mul", 0x107, 5),
            ("dp3", 0x107, 8), ("dp4", 0x107, 9),
        };
        var vs = new (string, uint, uint)[]
        {
            ("rcp", 0x106, 6), ("rsq", 0x106, 7), ("min", 0x107, 0xA), ("max", 0x107, 0xB), ("slt", 0x107, 0xC), ("sge", 0x107, 0xD),
            ("exp", 0x106, 0xE), ("log", 0x106, 0xF), ("lit", 0x106, 0x10), ("dst", 0x107, 0x11), ("frc", 0x106, 0x13),
            ("m4x4", 0x107, 0x14), ("m4x3", 0x107, 0x15), ("m3x4", 0x107, 0x16), ("m3x3", 0x107, 0x17), ("m3x2", 0x107, 0x18),
            ("expp", 0x106, 0x4E), ("logp", 0x106, 0x4F),
        };
        var ps = new (string, uint, uint)[]
        {
            ("lrp", 0x108, 0x12), ("cnd", 0x108, 0x50), ("texcoord", 0x105, 0x40), ("texkill", 0x105, 0x41), ("tex", 0x105, 0x42),
            ("texbem", 0x106, 0x43), ("texbeml", 0x106, 0x44), ("texreg2ar", 0x106, 0x45), ("texreg2gb", 0x106, 0x46),
            ("texm3x2pad", 0x106, 0x47), ("texm3x2tex", 0x106, 0x48), ("texm3x3pad", 0x106, 0x49), ("texm3x3tex", 0x106, 0x4A),
            ("texm3x3diff", 0x106, 0x4B), ("texm3x3spec", 0x107, 0x4C), ("texm3x3vspec", 0x106, 0x4D),
            ("texm3x2depth", 0x106, 0x60), ("texbrdf", 0x107, 0x61), ("texdp3", 0x106, 0x62), ("texreg2rgb", 0x106, 0x63),
        };
        foreach (var (w, t, o) in both)
        {
            Assert.Equal((t, o, 0u), Look(w, 0));
            Assert.Equal((t, o, 0u), Look(w, 1));
        }
        foreach (var (w, t, o) in vs)
        {
            Assert.Equal((t, o, 0u), Look(w, 0));
            Assert.Equal((0x109u, 0xDEADu, 0xBEEFu), Look(w, 1));
        }
        foreach (var (w, t, o) in ps)
        {
            Assert.Equal((t, o, 0u), Look(w, 1));
            Assert.Equal((0x109u, 0xDEADu, 0xBEEFu), Look(w, 0));
        }
        foreach (var w in new[] { "x8", "sat", "r0", "oPos", "abcdefghijklmnop", "MOV" })
            Assert.Equal(0x109u, Look(w, 1).Item1);
    }

    [Fact]
    public void Opcode_modifiers_need_a_pixel_shader()
    {
        static (uint, uint, uint) Look(string word, uint ps)
        {
            var c = new EnbD3DXAssemblerContext { PixelShader = ps, Opcode = 0xDEAD, Modifiers = 0xBEEF };
            byte[] w = Encoding.Latin1.GetBytes(word);
            w.CopyTo(c.TokenText, 0);
            c.TokenText[w.Length] = 0;
            return (c.LookupOpcode(), c.Opcode, c.Modifiers);
        }
        Assert.Equal((0x106u, 1u, 0x1000000u), Look("mov_x2", 1));
        Assert.Equal((0x106u, 1u, 0x2000000u), Look("mov_x4", 1));
        Assert.Equal((0x106u, 1u, 0x3000000u), Look("mov_x8", 1));
        Assert.Equal((0x106u, 1u, 0xF000000u), Look("mov_d2", 1));
        Assert.Equal((0x106u, 1u, 0xE000000u), Look("mov_d4", 1));
        Assert.Equal((0x106u, 1u, 0xD000000u), Look("mov_d8", 1));
        Assert.Equal((0x106u, 1u, 0x100000u), Look("mov_sat", 1));
        Assert.Equal((0x106u, 1u, 0x1100000u), Look("mov_x2_sat", 1));
        Assert.Equal((0x104u, 0u, 0x100000u), Look("nop_sat", 1));
        foreach (var w in new[] { "mov_sat_x2", "mov_foo", "mov_", "mov_x2_", "mov__sat", "add_x4_sat_q", "mov_x2_x4", "mov_sat_sat" })
            Assert.Equal((0x109u, 0xDEADu, 0xBEEFu), Look(w, 1));
        foreach (var w in new[] { "mov_x2", "mov_sat", "mov_x2_sat" })
            Assert.Equal((0x109u, 0xDEADu, 0xBEEFu), Look(w, 0));
    }

    private static (uint Value, string Text, uint Errors, string? Error) Reg(string text, uint ps, uint index = 0, int indexed = 0)
    {
        var c = new EnbD3DXAssemblerContext { PixelShader = ps };
        byte[] t = Encoding.Latin1.GetBytes(text + "\0");
        uint v = c.ParseRegister(t, index, indexed);
        return (v, S(CStr(t)), c.ErrorCount, c.ErrorCount == 0 ? null : S(c.Errors.Items![0]));
    }

    [Fact]
    public void Vertex_shader_registers()
    {
        Assert.Equal((0x40000000u, "oPos", 0u, (string?)null), Reg("oPos", 0));
        Assert.Equal((0x40000002u, "oPts", 0u, (string?)null), Reg("oPts", 0));
        Assert.Equal((0x40000001u, "oFog", 0u, (string?)null), Reg("oFog", 0));
        Assert.Equal((0x1000000Fu, "v", 0u, (string?)null), Reg("v15", 0)); // the text cut at the digits
        Assert.Equal((0x0000000Bu, "r", 0u, (string?)null), Reg("r11", 0));
        Assert.Equal((0x20000060u, "c", 0u, (string?)null), Reg("c96", 0));
        Assert.Equal((0x20000FFFu, "c", 0u, (string?)null), Reg("c4095", 0));
        Assert.Equal((0x20000000u, "c", 0u, (string?)null), Reg("c4096", 0)); // & 0xFFF
        Assert.Equal((0x30000000u, "a", 0u, (string?)null), Reg("a0", 0));
        Assert.Equal((0x50000001u, "oD", 0u, (string?)null), Reg("oD1", 0));
        Assert.Equal((0x60000007u, "oT", 0u, (string?)null), Reg("oT7", 0));
        foreach (var bad in new[] { "v16", "r12", "a1", "oD2", "oT8", "oPos0", "x0", "c", "r0_bias", "r0x", "v" })
        {
            var r = Reg(bad, 0);
            Assert.Equal(0u, r.Value);
            Assert.Equal(bad, r.Text); // put back
            Assert.Equal($"(1) : (Assembly Error) invalid register '{bad}'", r.Error);
        }
        Assert.Equal((0x20002005u, "c", 0u, (string?)null), Reg("c", 0, 0x2005, 1));
        Assert.Equal((0x20000105u, "c", 0u, (string?)null), Reg("c", 0, 0x105, 1));
        Assert.Equal("(1) : (Assembly Error) invalid register 'r[5]'", Reg("r", 0, 5, 1).Error);
        Assert.Equal("(1) : (Assembly Error) invalid register 'c0[a0.x + 5]'", Reg("c0", 0, 0x2005, 1).Error);
    }

    [Fact]
    public void Pixel_shader_registers_and_source_modifiers()
    {
        Assert.Equal((0x10000001u, "v", 0u, (string?)null), Reg("v1", 1));
        Assert.Equal((0x00000007u, "r", 0u, (string?)null), Reg("r7", 1));
        Assert.Equal((0x2000000Fu, "c", 0u, (string?)null), Reg("c15", 1));
        Assert.Equal((0x30000003u, "t", 0u, (string?)null), Reg("t3", 1));
        Assert.Equal((0x02000000u, "r", 0u, (string?)null), Reg("r0_bias", 1));
        Assert.Equal((0x14000002u, "v", 0u, (string?)null), Reg("v2_bx2", 1));
        Assert.Equal((0x34000000u, "t", 0u, (string?)null), Reg("t0_sgn", 1));
        foreach (var bad in new[] { "v8", "r8", "c16", "t8", "oPos", "a0", "r0_bias2", "r0_x" })
            Assert.Equal($"(1) : (Assembly Error) invalid register '{bad}'", Reg(bad, 1).Error);
        Assert.Equal((0x2000000Fu, "c", 0u, (string?)null), Reg("c", 1, 0xF, 1));
        Assert.Equal((0x02000000u, "r", 0u, (string?)null), Reg("r_bias", 1)); // no digits: atoi gives 0
        Assert.Equal("(1) : (Assembly Error) invalid register 'c_bias[a0.x + 15]'", Reg("c_bias", 1, 0x200F, 1).Error);
        Assert.Equal("(1) : (Assembly Error) invalid register 'c[16]'", Reg("c", 1, 0x10, 1).Error);
        Assert.Equal("(1) : (Assembly Error) invalid register 'c[a0.x + 16]'", Reg("c", 1, 0x2010, 1).Error);
    }
}
