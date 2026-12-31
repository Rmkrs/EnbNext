using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using EnbNext.Assets;

namespace EnbNext.RetailRender.Tests;

/// <summary>The D3DX8 shader assembler, part 3: D3DXAssembleShader 008E89DB / 008F15CE over the byacc parser 008F1124
/// (tables read from the installed client.exe) and the actions 008F096F. The vs_1_1 text is the displacement shader at
/// 00B71650 of the installed client.exe; its tokens are worked by hand from the actions' asm (register 008EFDF1 | 0x80000000,
/// write masks 008EFCA7, swizzles 008EFD50, the negate action, the instruction actions' push order).</summary>
public sealed class EnbD3DXAssembleTests
{
    private const uint TextVa = 0x00B71650;
    private const int TextLength = 327; // with its 0
    private const string TextSha256 = "e45caf9877613f304add6ea6e4f17889145bebc02c87d60ce760b2e388a31adb";

    private static byte[] InstalledText()
    {
        string exe = EnbInstalledAssetLocator.TryLocate()?.ClientExecutablePath ?? throw new InvalidOperationException("no installed client.exe");
        byte[] image = File.ReadAllBytes(exe);
        int pe = BinaryPrimitives.ReadInt32LittleEndian(image.AsSpan(0x3C));
        int sections = BinaryPrimitives.ReadUInt16LittleEndian(image.AsSpan(pe + 6));
        int optionalSize = BinaryPrimitives.ReadUInt16LittleEndian(image.AsSpan(pe + 20));
        int optional = pe + 24;
        uint rva = TextVa - BinaryPrimitives.ReadUInt32LittleEndian(image.AsSpan(optional + 28));
        for (int s = 0; s < sections; s++)
        {
            var e = image.AsSpan(optional + optionalSize + s * 40, 40);
            uint va = BinaryPrimitives.ReadUInt32LittleEndian(e[12..]), raw = BinaryPrimitives.ReadUInt32LittleEndian(e[16..]), ptr = BinaryPrimitives.ReadUInt32LittleEndian(e[20..]);
            if (rva < va || rva - va + TextLength > raw) continue;
            byte[] bytes = image.AsSpan((int)(ptr + rva - va), TextLength).ToArray();
            Assert.Equal(TextSha256, Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant());
            return bytes[..^1];
        }
        throw new InvalidDataException("00B71650 not in a section");
    }

    private static uint[] Dwords(EnbD3DXBuffer b)
    {
        byte[] d = b.GetBufferPointer()!;
        var r = new uint[d.Length / 4];
        for (int i = 0; i < r.Length; i++) r[i] = BinaryPrimitives.ReadUInt32LittleEndian(d.AsSpan(i * 4));
        return r;
    }

    private static string Text(EnbD3DXBuffer b) => Encoding.Latin1.GetString(b.GetBufferPointer()!).TrimEnd('\0');

    private sealed class Modules(nint handle, nint library, EnbD3DXSystemValidator? validator) : IEnbSystemModules
    {
        public readonly List<string> Calls = [];
        public nint GetModuleHandle(string name) { Calls.Add("GetModuleHandle " + name); return handle; }
        public nint LoadLibrary(string name) { Calls.Add("LoadLibrary " + name); return library; }
        public EnbD3DXSystemValidator? GetProcAddress(nint module, string name) { Calls.Add($"GetProcAddress {module} {name}"); return validator; }
    }

    private static readonly uint[] Header = Encoding.ASCII.GetBytes("D3DX8 Shader Assembler Version 0.91\0").Chunk(4)
        .Select(c => BinaryPrimitives.ReadUInt32LittleEndian(c)).ToArray();

    [Fact]
    public void The_displacement_vertex_shader_assembles_to_its_tokens()
    {
        byte[] text = InstalledText();
        var shader = new EnbD3DXBufferSlot();
        var constants = new EnbD3DXBufferSlot();
        var errors = new EnbD3DXBufferSlot();
        Assert.Equal(0, EnbD3DXAssemble.AssembleShader(new Modules(0, 0, null), text, text.Length, 0, constants, shader, errors));
        Assert.Null(errors.Value);
        Assert.Equal(0, constants.Value!.GetBufferSize());
        uint[] expected =
        [
            0xFFFE0101, 0x0009FFFE, .. Header,
            0x00000001, 0x800F0000, 0x90E40000,             // mov r0, v0
            0x00000001, 0x800F0002, 0x90E40003,             // mov r2, v3
            0x00000008, 0x80080002, 0x80E40002, 0x80E40002, // dp3 r2.w, r2, r2
            0x00000007, 0x80080002, 0x80FF0002,             // rsq r2.w, r2.w
            0x00000005, 0x800F0002, 0x80E40002, 0x80FF0002, // mul r2, r2, r2.w
            0x00000005, 0x800F0001, 0x80E40002, 0xA0000005, // mul r1, r2, c5.x
            0x00000001, 0x80010003, 0x90FF0003,             // mov r3.x, v3.w
            0x00000005, 0x80070001, 0x80A40001, 0x80000003, // mul r1.xyz, r1.xyz, r3.x
            0x00000002, 0x80070000, 0x80A40000, 0x80A40001, // add r0.xyz, r0.xyz, r1.xyz
            0x00000014, 0x800F0001, 0x80E40000, 0xA0E40006, // m4x4 r1, r0, c6
            0x00000001, 0xC00F0000, 0x80E40001,             // mov oPos, r1
            0x00000001, 0xE0030000, 0x90540007,             // mov oT0.xy, v7.xy
            0x00000001, 0xE0030001, 0x90540008,             // mov oT1.xy, v8.xy
            0x00000002, 0x800F0001, 0x80E40001, 0xA100000A, // add r1, r1, -c10.x
            0x00000006, 0x80020001, 0xA0AA000A,             // rcp r1.y, c10.z
            0x00000004, 0xC0010001, 0x81AA0001, 0x80550001, 0xA055000B, // mad oFog.x, -r1.z, r1.y, c11.y
            0x0000FFFF,
        ];
        Assert.Equal(expected, Dwords(shader.Value!));
    }

    [Fact]
    public void Debug_info_puts_the_text_and_line_comments()
    {
        byte[] text = InstalledText();
        var shader = new EnbD3DXBufferSlot();
        Assert.Equal(0, EnbD3DXAssemble.AssembleShader(new Modules(0, 0, null), text, text.Length, 1, null, shader, null));
        uint[] d = Dwords(shader.Value!);
        Assert.Equal(0xFFFE0101u, d[0]);
        Assert.Equal(0x0053FFFEu, d[11]); // (326 + 3) << 14, + 0x10000, | 0xFFFE
        Assert.Equal(0x54584554u, d[12]);
        var padded = new byte[82 * 4];
        text.CopyTo(padded, 0);
        for (int i = 0; i < 82; i++) Assert.Equal(BinaryPrimitives.ReadUInt32LittleEndian(padded.AsSpan(i * 4)), d[13 + i]);
        string s = Encoding.Latin1.GetString(text);
        uint line = 1 + (uint)s[..s.IndexOf("mov r0", StringComparison.Ordinal)].Count(c => c == '\n');
        Assert.Equal(new uint[] { 0x2FFFE, 0x454E494C, line, 0x00000001, 0x800F0000, 0x90E40000 }, d[95..101]);
        Assert.Equal(0xFFFFu, d[^1]);
    }

    [Fact]
    public void A_syntax_error_fails_with_the_error_text()
    {
        byte[] text = Encoding.ASCII.GetBytes("vs.1.1\nmov r0,\n");
        var shader = new EnbD3DXBufferSlot();
        var errors = new EnbD3DXBufferSlot();
        Assert.Equal(unchecked((int)0x88760B59), EnbD3DXAssemble.AssembleShader(new Modules(0, 0, null), text, text.Length, 0, null, shader, errors));
        Assert.Null(shader.Value);
        string e = Text(errors.Value!);
        Assert.StartsWith("(", e);
        Assert.EndsWith(" : (Assembly Error) syntax error\n", e);

        var version = new EnbD3DXBufferSlot();
        byte[] bad = Encoding.ASCII.GetBytes("vs.1.300\nmov r0, v0\n");
        Assert.Equal(unchecked((int)0x88760B59), EnbD3DXAssemble.AssembleShader(new Modules(0, 0, null), bad, bad.Length, 0, null, null, version));
        Assert.Equal("(1) : (Assembly Error) invalid version\n", Text(version.Value!));

        Assert.Equal(unchecked((int)0x8876086C), EnbD3DXAssemble.AssembleShader(new Modules(0, 0, null), text, 0, 0, null, shader, errors));
    }

    [Fact]
    public void Registers_errors_reach_the_error_buffer()
    {
        byte[] text = Encoding.ASCII.GetBytes("vs.1.1\nmov r12, v0\n");
        var errors = new EnbD3DXBufferSlot();
        Assert.Equal(unchecked((int)0x88760B59), EnbD3DXAssemble.AssembleShader(new Modules(0, 0, null), text, text.Length, 0, null, null, errors));
        Assert.Contains(" : (Assembly Error) invalid register 'r12'\n", Text(errors.Value!));
    }

    [Fact]
    public void The_system_validator_goes_through_the_host_seam()
    {
        byte[] text = InstalledText();

        var none = new Modules(0, 0, null);
        var shader = new EnbD3DXBufferSlot();
        Assert.Equal(0, EnbD3DXAssemble.AssembleShader(none, text, text.Length, 0, null, shader, null));
        Assert.Equal(new[] { "GetModuleHandle d3d8.dll", "LoadLibrary d3d8.dll" }, none.Calls);

        byte[]? seen = null;
        bool asked = false;
        var failing = new Modules(0, 7, (byte[] f, bool r, out byte[]? errors) =>
        {
            seen = f;
            asked = r;
            errors = Encoding.ASCII.GetBytes("bad shader");
            return unchecked((int)0x80004005);
        });
        var errorsSlot = new EnbD3DXBufferSlot();
        Assert.Equal(unchecked((int)0x88760B59), EnbD3DXAssemble.AssembleShader(failing, text, text.Length, 0, null, shader, errorsSlot));
        Assert.Equal(new[] { "GetModuleHandle d3d8.dll", "LoadLibrary d3d8.dll", "GetProcAddress 7 ValidateVertexShader" }, failing.Calls);
        Assert.Same(shader.Value!.GetBufferPointer(), seen);
        Assert.True(asked);
        Assert.Equal("bad shader\n", Text(errorsSlot.Value!));

        var skipped = new Modules(3, 0, (byte[] f, bool r, out byte[]? errors) => throw new InvalidOperationException("called"));
        Assert.Equal(0, EnbD3DXAssemble.AssembleShader(skipped, text, text.Length, 2, null, shader, null));
        Assert.Empty(skipped.Calls);
    }
}
