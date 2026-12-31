using System.Numerics;
using EnbNext.RetailRender;
using Xunit;

namespace EnbNext.RetailRender.Tests;

/// <summary>WW3D Render2DTextClass (00972FA0, 00973450, 009738E0, 00973940, 00973570, 00973870, 00973360).</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbRender2DTextTests : IDisposable
{
    private readonly bool _savedBias = EnbRender2DRenderer.BiasEnabled;

    public EnbRender2DTextTests() => EnbRender2DRenderer.BiasEnabled = false;

    public void Dispose() => EnbRender2DRenderer.BiasEnabled = _savedBias;

    internal static EnbFont3DInstanceClass MakeFont()
    {
        var data = new EnbFont3DDataClass { VHeight = 0.0625f };
        var font = new EnbFont3DInstanceClass { FontData = data, ScaledHeight = 12f };
        for (int i = 0; i < 256; i++)
        {
            font.ScaledSpacingTable[i] = 8f;
            font.ScaledWidthTable[i] = 7f;
            data.UOffsetTable[i] = i / 256f;
            data.VOffsetTable[i] = 0.5f;
            data.UWidthTable[i] = 0.03125f;
        }
        return font;
    }

    [Fact]
    public void TheConstructorTakesThe640By480RangeAndTheFontsBlockUV()
    {
        var font = MakeFont();
        var t = new EnbRender2DTextRenderer(font);
        Assert.Equal(BitConverter.Int32BitsToSingle(0x3B4CCCCD), t.ScaleX);
        Assert.Equal(0f, t.OffsetX);
        Assert.Same(font, t.Font);
        float dx = ((0.03125f + 0f) - 0f) * -0.25f;
        Assert.Equal(0f - dx, t.BlockUV.Left);
        Assert.Equal(dx + 0.03125f, t.BlockUV.Right);
    }

    [Fact]
    public void ACharacterAddsAQuadAndAdvancesTheCursor()
    {
        var t = new EnbRender2DTextRenderer(MakeFont()) { Location = new Vector2(10f, 20f) };
        t.Reset();
        t.DrawText("AB"u8, 0xFFFF0000u);
        Assert.Equal(8, t.Vertices.ActiveCount);
        Assert.Equal(12, t.Indices.ActiveCount);
        Assert.Equal(26f, t.Cursor.X);
        Assert.Equal(t.ConvertVert(18f, 32f), t.Vertices[5]);
        Assert.Equal(new Vector2('A' / 256f, 0.5625f), t.UVCoordinates[1]);
        Assert.Equal(0xFFFF0000u, t.Colors[7]);
        Assert.Equal(10f, t.DrawExtents.Left);
        Assert.Equal(25f, t.DrawExtents.Right);
        Assert.Equal(32f, t.TotalExtents.Bottom);
    }

    [Fact]
    public void ASpaceAdvancesWithoutAQuadAndANewlineWraps()
    {
        var t = new EnbRender2DTextRenderer(MakeFont()) { Location = new Vector2(10f, 20f) };
        t.Reset();
        t.DrawText("A B\nC"u8, 0xFFFFFFFFu);
        Assert.Equal(12, t.Vertices.ActiveCount);
        Assert.Equal(18f, t.Cursor.X);
        Assert.Equal(32f, t.Cursor.Y);
    }

    [Fact]
    public void AWordPastTheWrapWidthStartsANewLine()
    {
        var t = new EnbRender2DTextRenderer(MakeFont()) { Location = new Vector2(0f, 0f) };
        t.Reset();
        t.WrapWidth = 30f;
        t.DrawText("AB CD"u8, 0xFFFFFFFFu);
        // after "AB" the cursor is 16; the space + "CD" = 24 + 16 = 40 is past 30: wrap, the space not drawn.
        Assert.Equal(16f, t.Cursor.X);
        Assert.Equal(12f, t.Cursor.Y);
        Assert.Equal(16, t.Vertices.ActiveCount);
    }

    [Fact]
    public void AClippedCharacterOnlyAdvances()
    {
        var t = new EnbRender2DTextRenderer(MakeFont());
        t.Reset();
        t.IsClippedEnabled = true;
        t.ClipRect = new EnbRectClass(0f, 0f, 10f, 100f);
        t.DrawChar('A', 1u);
        t.DrawChar('B', 1u);
        Assert.Equal(4, t.Vertices.ActiveCount);
        Assert.Equal(16f, t.Cursor.X);
    }

    [Fact]
    public void ResetClearsTheQuadsAndReturnsTheCursorToTheLocation()
    {
        var t = new EnbRender2DTextRenderer(MakeFont()) { Location = new Vector2(5f, 6f) };
        t.DrawText(new byte[] { 0x80, 0 }, 1u);
        Assert.Equal(4, t.Vertices.ActiveCount);
        t.Reset();
        Assert.Equal(0, t.Vertices.ActiveCount);
        Assert.Equal(new Vector2(5f, 6f), t.Cursor);
        Assert.Equal(0f, t.TotalExtents.Right);
    }
}
