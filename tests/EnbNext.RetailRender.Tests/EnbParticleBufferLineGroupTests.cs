using System.Numerics;
using EnbNext.RetailRender;
using Xunit;

namespace EnbNext.RetailRender.Tests;

[Collection("RetailRenderStatics")]
public sealed class EnbParticleBufferLineGroupTests : IDisposable
{
    private readonly EnbW3DAssetManager? _saved = EnbW3DAssetManager.Instance;
    private readonly EnbDX8Wrapper _dx8 = new(new RecordingDX8Device()) { Caps = TestCaps.Make(), TextureClock = 1000 };

    public EnbParticleBufferLineGroupTests() => EnbW3DAssetManager.Instance = new EnbW3DAssetManager { Dx8 = _dx8 };

    public void Dispose() => EnbW3DAssetManager.Instance = _saved;

    private static EnbParticleProperty<float> F(float start) => new() { Start = start };

    private static EnbParticleBufferClass Make(int mode, int maxNum = 4) =>
        new(null, maxNum, new EnbParticleProperty<Vector3> { Start = new Vector3(0.25f, 0.5f, 0.75f) }, F(0.5f), F(2f),
            F(0f), 0f, F(3f), F(0f), Vector3.Zero, 1f, null, 0, false, mode, 2,
            mode == 2 ? EnbParticleLineProperties.Default : null);

    private static int Bits(float f) => BitConverter.SingleToInt32Bits(f);

    [Fact]
    public void TextureSlotsGoToTheRendererWithReferences()
    {
        foreach (int mode in new[] { 0, 2, 3 })
        {
            var b = Make(mode);
            var t = new EnbTextureClass(_dx8, "a.tga", 0, 0, false);
            b.SetTexture(t);
            Assert.Equal(2, t.RefCount);
            Assert.Same(t, b.GetTexture());
            Assert.Equal(3, t.RefCount);
            Assert.Equal(2, b.LineColorMode());
            Assert.Equal(3, t.RefCount);
        }
    }

    [Theory]
    [InlineData(0x40u, 1)]
    [InlineData(0x4020u, 0)]
    [InlineData(0x4060u, 0)]
    [InlineData(0x80A0u, 3)]
    [InlineData(0x40000u, 3)]
    [InlineData(0x4080u, 2)]
    [InlineData(0u, 2)]
    public void LineColorModeFollowsTheShader(uint shader, int expected)
    {
        var b = Make(3);
        b.LineGroup!.Shader = shader;
        Assert.Equal(expected, b.LineColorMode());
    }

    [Fact]
    public void SetArraysTakesThePositionsCountWithoutATable()
    {
        var g = new EnbLineGroupClass();
        var pos = EnbShareBuffer<Vector3>.MakeZeroed(7);
        g.SetArrays(pos, default, default, default, default, default, default, -1);
        Assert.Equal(7, g.Field20);
        Assert.Equal(2, pos.RefCount);
        var table = EnbShareBuffer<int>.MakeZeroed(7);
        g.SetArrays(default, default, default, default, table, default, default, -1);
        Assert.Equal(-1, g.Field20);
        Assert.Equal(1, pos.RefCount);
        Assert.Equal(table, g.Table);
    }

    [Fact]
    public void DrawSetsTheConstantsAndTheWordsByTheMode()
    {
        var b = Make(3);
        b.LineGroup!.Shader = 0x40;
        var ri77_25 = default(EnbRenderInfoClass);
        b.DrawLineGroup(ref ri77_25!);
        var g = b.LineGroup;
        Assert.Equal(new[] { 0.25f, 0.5f, 0.75f, 0.5f }, g.Field34.ToArray());
        Assert.Equal(2f, g.DefaultSize);
        Assert.Equal(3f, g.DefaultU);
        Assert.Equal(Enumerable.Repeat(0x3F800000, 4), g.Field48.ToArray());
        Assert.Equal(b.Position0, g.Positions);
        Assert.Equal(b.TailPosition, g.Tails);
        Assert.Equal(b.APT, g.Table);
        Assert.Equal(b.UCoord, g.Us);
        Assert.Equal(0, g.Field20);

        g.Shader = 0;
        var ri90_25 = default(EnbRenderInfoClass);
        b.DrawLineGroup(ref ri90_25!);
        Assert.Equal(new[] { Bits(0.25f), Bits(0.5f), Bits(0.75f), Bits(0.5f) }, g.Field48.ToArray());

        g.Shader = 0x80A0;
        var ri94_25 = default(EnbRenderInfoClass);
        b.DrawLineGroup(ref ri94_25!);
        Assert.Equal(new[] { Bits(0.25f), Bits(0.5f), Bits(0.75f), 0 }, g.Field48.ToArray());
        Assert.True(b.Buffer1F8.IsNull);
    }

    [Fact]
    public void DrawCopiesTheColourBufferIntoTheWords()
    {
        var b = Make(3);
        var g = b.LineGroup!;
        b.Alpha = EnbShareBuffer<float>.MakeZeroed(4);
        b.Alpha[1] = 0.5f;
        g.Shader = 0;
        var ri107_25 = default(EnbRenderInfoClass);
        b.DrawLineGroup(ref ri107_25!);
        Assert.False(b.Buffer1F8.IsNull);
        Assert.Equal(b.Buffer1F8, g.Words);
        Assert.Equal(b.Buffer1DC, g.Colours);
        Assert.Equal(new Vector4(1f, 1f, 1f, 0.5f), b.Buffer1F8[1]);
        var kept = b.Buffer1F8;

        g.Shader = 0x80A0;
        var ri115_25 = default(EnbRenderInfoClass);
        b.DrawLineGroup(ref ri115_25!);
        Assert.Equal(kept, b.Buffer1F8);
        Assert.Equal(new Vector4(1f, 1f, 1f, 0f), b.Buffer1F8[1]);

        g.Shader = 0x40;
        var ri120_25 = default(EnbRenderInfoClass);
        b.DrawLineGroup(ref ri120_25!);
        Assert.True(b.Buffer1F8.IsNull);
        Assert.Equal(0, kept.RefCount);
    }

    [Fact]
    public void TheFirstColourPassesTheX87Stack()
    {
        var b = Make(3);
        b.LineGroup!.Shader = 0x80A0;
        b.ColorKeyFrameValues[0] = new Vector3(BitConverter.Int32BitsToSingle(0x7F800001), 0.5f, 0.75f);
        var ri131_25 = default(EnbRenderInfoClass);
        b.DrawLineGroup(ref ri131_25!);
        Assert.Equal(new[] { 0x7FC00001, Bits(0.5f), Bits(0.75f), 0 }, b.Words15C.ToArray());
    }
}
