using System.Text;

namespace EnbNext.RetailRender.Tests;

/// <summary>The D3DX throws, now retail's behaviour: 008F5164 gives no codec for a format it does not know (the blit
/// 008EC251 then skips its filters), the assembler context's file name at +0x1BC runs on into +0x2BC / +0x2C0 as retail's
/// unbounded copies do, and 008F15CE's validation without a shader buffer faults on the stale argument slot.</summary>
public sealed unsafe class EnbRetailFaithfulD3DXThrowTests
{
    private static EnbD3DXPixelBlock Block(uint format) => new()
    {
        Bits = new byte[16], Format = format, Pitch = 4, SlicePitch = 16,
        Left = 0, Top = 0, Right = 4, Bottom = 4, Front = 0, Back = 1,
    };

    [Fact]
    public void UnknownFormatHasNoCodecAndTheBlitFails()
    {
        Assert.Null(TestCodec.Make(Block(0x99)));
        Assert.Equal(EnbD3DXSurface.Fail, EnbD3DXSurface.Blit(Block(0x99), Block(0x32), 1));
        Assert.Equal(EnbD3DXSurface.Fail, EnbD3DXSurface.Blit(Block(0x32), Block(0x99), 1));
    }

    [Fact]
    public void KnownFormatsNameTheirPortChunks()
    {
        Assert.True(TestCodec.Make(Block(0x16))!.Is(typeof(EnbD3DXX8R8G8B8Codec)));
        Assert.True(TestCodec.Make(Block(0x31545844))!.Is(typeof(EnbD3DXDxtCodec)));
        Assert.True(TestCodec.Make(Block(0x59565955))!.Is(typeof(EnbD3DXYuvCodec)));
    }

    [Fact]
    public void FileNameRunsOnIntoTheLastLine()
    {
        var c = new EnbD3DXAssemblerContext();
        Assert.Equal(0x208, c.FileName.Length);
        var name = new byte[0x102];
        name.AsSpan(0, 0x101).Fill((byte)'a');
        name.CopyTo(c.FileName);
        Assert.Equal(0x61u, c.LastLine);
        c.LastLine = 0;
        Assert.Equal(0, c.FileName[0x100]);
        c.LastFileName[0] = (byte)'b';
        Assert.Equal((byte)'b', c.NameBlock[0x104]);
    }

    private sealed class Modules : IEnbSystemModules
    {
        public nint GetModuleHandle(string name) => 1;
        public nint LoadLibrary(string name) => 1;
        public EnbD3DXSystemValidator? GetProcAddress(nint module, string name) => (byte[] tokens, bool returnErrors, out byte[]? errors) =>
        {
            errors = null;
            return 0;
        };
    }

    [Fact]
    public void ValidationWithoutAShaderBufferFaults()
    {
        byte[] text = Encoding.ASCII.GetBytes("vs.1.1\nmov oPos, v0\n");
        Assert.Throws<NullReferenceException>(() => EnbD3DXAssemble.AssembleShader(new Modules(), text, text.Length, 0, null, null, null));
    }
}
