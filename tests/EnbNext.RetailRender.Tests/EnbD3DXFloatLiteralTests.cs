using System.Buffers.Binary;
using System.Text;

namespace EnbNext.RetailRender.Tests;

/// <summary>The D3DX8 shader assembler, part 4: the float literal action (code 49, sscanf "%f" 00A28059 of +0xB0) over
/// the VS2003 CRT path _input 00A33CE0 / __fassign 00A2E4CC / _atoflt 00A3D677 (__strgtold12 00A3D932, __mtold12
/// 00A3F400, __multtenpow12 00A3F97A, __ld12mul 00A3F75A, _ld12cvt 00A3D40A). The bits are worked by hand from the asm;
/// where the CRT rounding differs from round-to-nearest-even the expectation says so: _RoundMan 00A3D2AF raises only
/// when the bit at the precision is set and _ZeroTail(precision + 1) finds a set bit after position 25 (so an exact
/// half, and a 3/4 with nothing below, are cut), and a denormal is rounded at position 24 before the shift by the
/// exponent width + 1.</summary>
public sealed class EnbD3DXFloatLiteralTests
{
    private static uint Scan(string text)
    {
        Assert.Equal(1, EnbCrtFloatScan.Installed.ScanFloat(Encoding.ASCII.GetBytes(text + "\0"), out uint bits));
        return bits;
    }

    [Theory]
    [InlineData("0.5", 0x3F000000u)]
    [InlineData("1.5", 0x3FC00000u)]
    [InlineData("2.0", 0x40000000u)]
    [InlineData("0.1", 0x3DCCCCCDu)]          // 1 * 10^-1 (00BD3170 entry 0, extension 0xCCCD: its low dword less one)
    [InlineData("1e-3", 0x3A83126Fu)]
    [InlineData("3e-2f", 0x3CF5C28Fu)]        // the 'f' ends the "%f" collection
    [InlineData("1e+2", 0x42C80000u)]         // the '+' is dropped by _input
    [InlineData("1e", 0x3F800000u)]           // "1e" collected; __strgtold12 stops at the 'e' (state 6, no digit)
    [InlineData("0", 0x00000000u)]
    [InlineData("0.000", 0x00000000u)]
    [InlineData("3.4028235e38", 0x7F7FFFFFu)] // below FLT_MAX + half an ulp
    [InlineData("1e39", 0x7F800000u)]         // exponent 129 >= max 128: infinity (status 1)
    [InlineData("1e40", 0x7F800000u)]
    [InlineData("1e9999", 0x7F800000u)]       // the exponent above 0x1450: __strgtold12 overflow
    [InlineData("1e-9999", 0x00000000u)]      // below -0x1450: underflow
    [InlineData("1.17549435e-38", 0x00800000u)] // just under 2^-126: the rounding carries into exponent -126
    [InlineData("16777217", 0x4B800000u)]     // 2^24 + 1: an exact half, cut (as RNE)
    [InlineData("16777219", 0x4B800001u)]     // 2^24 + 3: an exact half, cut (RNE gives 0x4B800002)
    [InlineData("33554435", 0x4C000000u)]     // 2^25 + 3: round bit and bit 25 set, nothing after: cut (RNE 0x4C000001)
    [InlineData("1e-45", 0x00000000u)]        // denormal: 1.4 * 2^-150, the bit at 2^-150 shifted out (RNE 0x00000001)
    [InlineData("0.1000000000000000000000000001", 0x3DCCCCCDu)] // over 25 digits: the rest ignored after the point
    public void Literals_give_the_CRT_float_bits(string text, uint bits) => Assert.Equal(bits, Scan(text));

    [Fact]
    public void A_text_without_digits_assigns_nothing()
    {
        Assert.Equal(0, EnbCrtFloatScan.Installed.ScanFloat(Encoding.ASCII.GetBytes("e5\0"), out _));
        Assert.Equal(0, EnbCrtFloatScan.Installed.ScanFloat(Encoding.ASCII.GetBytes(".\0"), out _));
    }

    [Fact]
    public void Def_constants_take_the_float_literals()
    {
        byte[] text = Encoding.ASCII.GetBytes("vs.1.1\ndef c0, 1.5, -2.0, 0.1, 3e-2f\ndef c1, 1e40, 0.5, 1e-3, 3.4028235e38\nmov oPos, c0\n");
        var constants = new EnbD3DXBufferSlot();
        var shader = new EnbD3DXBufferSlot();
        var errors = new EnbD3DXBufferSlot();
        int hr = EnbD3DXAssemble.AssembleShader(new NoModules(), text, text.Length, 0, constants, shader, errors);
        Assert.True(hr == 0, errors.Value is null ? $"0x{hr:X8}" : Encoding.Latin1.GetString(errors.Value.GetBufferPointer()!));
        byte[] d = constants.Value!.GetBufferPointer()!;
        var dw = new uint[d.Length / 4];
        for (int i = 0; i < dw.Length; i++) dw[i] = BinaryPrimitives.ReadUInt32LittleEndian(d.AsSpan(i * 4));
        Assert.True(Contains(dw, [0x3FC00000u, 0xC0000000u, 0x3DCCCCCDu, 0x3CF5C28Fu]), "c0");
        Assert.True(Contains(dw, [0x7F800000u, 0x3F000000u, 0x3A83126Fu, 0x7F7FFFFFu]), "c1");
    }

    private static bool Contains(uint[] all, uint[] part)
    {
        for (int i = 0; i + part.Length <= all.Length; i++)
            if (all.AsSpan(i, part.Length).SequenceEqual(part)) return true;
        return false;
    }

    private sealed class NoModules : IEnbSystemModules
    {
        public nint GetModuleHandle(string name) => 0;
        public nint LoadLibrary(string name) => 0;
        public EnbD3DXSystemValidator? GetProcAddress(nint module, string name) => null;
    }
}
