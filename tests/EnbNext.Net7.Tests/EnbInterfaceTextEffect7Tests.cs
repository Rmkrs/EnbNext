using System.Numerics;
using EnbNext.Engine;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>The text element's effect step 006CA0C0, cases 7 (the moves), 8 (the move home), 9 (the scale ramp), 0xB
/// (the colour max) and 0xC (the offsets), and 006D5B10 (the clip size). These build the element through its
/// constructor 006D47C0 (EnbInterfaceTextTestSetup).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbInterfaceTextEffect7Tests : IDisposable
{
    private readonly EnbInterfaceTextTestSetup _text = new();

    public void Dispose() => _text.Dispose();

    private static readonly float Move = BitConverter.Int32BitsToSingle(0x3CA3D70A);
    private static readonly float Ramp = BitConverter.Int32BitsToSingle(0x3B03126F);

    /// <summary>The element built by 006D47C0 (default text), with the timer +0x270 / +0x274 and the scales +0x4DC /
    /// +0x4E0 these tests start from.</summary>
    private EnbInterfaceTextElementRenderObj Timed()
    {
        var o = _text.Element();
        o.Fields270[0] = 150;
        o.Fields270[1] = 50;
        o.Field4DC = 2f;
        o.Field4E0 = 4f;
        return o;
    }

    private static EnbTextEffect Effect(int type, int direction, float initial, float intensity, float speed)
        => new() { Type = type, Direction = direction, Initial = initial, Intensity = intensity, Speed = speed };

    private static float X(float speed) => ((float)100 * speed) * Move;

    [Fact]
    public void TypeSevenMovesTheTextByItsDirection()
    {
        var o = Timed();
        o.Position47C = new Vector3(10f, 20f, 0f);
        o.Byte4C5 = 1;
        o.StepEffect(Effect(7, 1, 0f, 0f, 1f));
        Assert.Equal(X(1f) / 4f + 20f, o.Position47C.Y);
        Assert.Equal(0, o.Byte4C5);

        o.Field460 = 1;
        o.Field454 = 21f;
        o.StepEffect(Effect(7, 1, 0f, 0f, 1f));
        Assert.Equal(21f, o.Position47C.Y);
        o.Field454 = 100f;
        o.StepEffect(Effect(7, 1, 0f, 0f, 1f));
        Assert.Equal(X(1f) + 21f, o.Position47C.Y);

        float y = o.Position47C.Y;
        o.StepEffect(Effect(7, 2, 0f, 0f, 1f));
        Assert.Equal(y - X(1f) / 4f, o.Position47C.Y);
        o.StepEffect(Effect(7, 4, 0f, 0f, 1f));
        Assert.Equal(X(1f) / 2f + 10f, o.Position47C.X);
        o.Byte4C5 = 1;
        o.StepEffect(Effect(7, 5, 0f, 0f, 1f));
        Assert.Equal(1, o.Byte4C5);
    }

    [Fact]
    public void TypeSevenDirectionThreeRunsAlongTheStyleWidthOrTheBone()
    {
        var o = Timed();
        o.Position47C = new Vector3(10f, 0f, 0f);
        o.Byte4C5 = 1;
        o.StepEffect(Effect(7, 3, 0f, 0f, 1f));
        Assert.Equal(10f, o.Position47C.X);
        Assert.Equal(1, o.Byte4C5);

        // An owner without the bone: the style's width +0x60 wraps the run.
        o.Owner = new TestRenderObjClass();
        o.Style.F60 = 0.001f;
        o.Field458 = 0.4f;
        o.StepEffect(Effect(7, 3, 0f, 0f, 1f));
        float d = X(1f) / 2f;
        float s = 0.001f * 640f;
        float run = d + 0.4f;
        Assert.True(run > s);
        Assert.Equal(s + (10f - d), o.Position47C.X);
        Assert.Equal(run - s, o.Field458);
        Assert.Equal(0, o.Byte4C5);

        // The bone found and +0x60 at 0: the run wraps at the clip width.
        var bone = new TestRenderObjClass { Name = "BONE" };
        o.Owner = new TestRenderObjClass { SubObjects = [bone] };
        o.Style.String10.AssignCString("BONE\0"u8);
        o.Style.F60 = 0f;
        o.Field424 = 5;
        o.Field42C = 4;
        o.Position47C = new Vector3(10f, 0f, 0f);
        o.Field458 = 3.5f;
        int i = (int)EnbX87.Ftol(bone.GetBoundingBox().Extent.X * BitConverter.Int32BitsToSingle(0x3FF33333));
        o.ClipSize(out float w, out float h);
        Assert.Equal(5f * (640f / 800f), w);
        Assert.Equal(4f * (480f / 600f), h);
        o.StepEffect(Effect(7, 3, 0f, 0f, 1f));
        Assert.True(w > i);
        Assert.True(d + 3.5f > w);
        Assert.Equal((w + (float)i) + (10f - d), o.Position47C.X);
        Assert.Equal((float)-i, o.Field458);
    }

    [Fact]
    public void TypeEightStepsHomeAndFlagsArrival()
    {
        var o = Timed();
        o.Byte302 = 1;
        o.Field464 = 100f;
        o.Field468 = 50f;
        o.Style.F3C = 0.5f;
        o.Style.F40 = 0.25f;
        float gx = 0.5f * 640f - 100f;
        float gy = 0.25f * 480f - 50f;
        o.Position47C = new Vector3(gx - 0.5f, gy + 100f, 0f);
        o.Byte404 = 1;
        o.StepEffect(Effect(8, 0, 0f, 0f, 1f));
        Assert.Equal(gx, o.Position47C.X);
        Assert.Equal(gy + 100f - X(1f) / 4f, o.Position47C.Y);
        Assert.Equal(0, o.Byte404);
        o.Position47C = new Vector3(gx, gy, 0f);
        o.StepEffect(Effect(8, 0, 0f, 0f, 1f));
        Assert.Equal(1, o.Byte404);
    }

    [Fact]
    public void TypeNineRampsTheScale()
    {
        var o = Timed();
        o.Field2F4 = 1f;
        o.StepEffect(Effect(9, 0, -1f, 2f, 1f));
        Assert.Equal(1f + 100f * Ramp, o.Field2F4);
        Assert.Equal(2, o.Fields254[4]);
        Assert.Equal(0, o.Fields270[6]);

        o = Timed();
        o.Fields270[6] = 200;
        o.StepEffect(Effect(9, 0, 1f, 2f, 1f));
        Assert.Equal(Ramp * 200f + 1f, o.Field2F4);
        Assert.Equal(300, o.Fields270[6]);
        o.Fields270[6] = 100000;
        o.StepEffect(Effect(9, 0, 1f, 2f, 1f));
        Assert.Equal(2f, o.Field2F4);
        Assert.Equal(1, o.Byte404);

        o = Timed();
        o.Fields270[6] = 200;
        o.StepEffect(Effect(9, 0, 2f, 1f, 1f));
        Assert.Equal(2f - Ramp * 200f, o.Field2F4);
        o = Timed();
        o.Field2F4 = 7f;
        o.StepEffect(Effect(9, 0, 1f, 1f, 1f));
        Assert.Equal(7f, o.Field2F4);
        Assert.Equal(100, o.Fields270[6]);
    }

    [Fact]
    public void TypeElevenTakesTheBrighterChannelsAndTwelveTheOffsets()
    {
        var o = Timed();
        o.Colour1E0 = new EnbTextColour { Red = 10, Green = 200, Blue = 30 };
        o.Colour1E4 = new EnbTextColour { Red = 100, Green = 20, Blue = 30 };
        o.Byte4C5 = 1;
        o.StepEffect(Effect(0xB, 0, 0f, 0f, 1f));
        float k = BitConverter.Int32BitsToSingle(0x3B80806E);
        Assert.Equal(100f * k, o.Colour4A4.X);
        Assert.Equal(200f * k, o.Colour4A4.Y);
        Assert.Equal(30f * k, o.Colour4A4.Z);
        Assert.Equal(2, o.Fields254[1]);
        Assert.Equal(0, o.Byte4C5);

        o.StepEffect(new EnbTextEffect { Type = 0xC, OffsetX = 3.7f, OffsetY = -2.2f });
        Assert.Equal(1, o.Field444);
        Assert.Equal((int)EnbX87.Ftol(3.7f), o.Field418);
        Assert.Equal((int)EnbX87.Ftol(-2.2f), o.Field41C);
        Assert.Equal(1, o.Byte404);
    }
}
