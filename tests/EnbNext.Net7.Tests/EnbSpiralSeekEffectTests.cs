using System.Numerics;
using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>Class 5 SpiralSeekEffect (006EB150 / 006F0B10, vtable 00B00438: 006F0CC0, 006F0D40).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbSpiralSeekEffectTests : IDisposable
{
    private readonly EnbReadFiles _read = new();

    public void Dispose() => _read.Dispose();

    private const string Ini =
        "[EFFECT-80]\nEffectClass=SpiralSeekEffect\nBaseAssetID=12\nDuration=2\nSpiralRadius=3\nSpiralSpinRate=1000\nResetMappers=1\n";

    private sealed class Client(uint time) : IEnbGameObjectClient
    {
        public void RemoveGameObjectAndNotify(uint id) { }
        public IEnbMainViewSClient? GetSClient() => null;
        public EnbEffectBase? FindLiveEffectById(uint id) => null;
        public uint Id112C => 0;
        public uint Time10BC { get; set; } = time;
        public float ZMin10D4 => 0; public float ZMax10D8 => 0; public float XMin10DC => 0;
        public float YMin10E0 => 0; public float XMax10E4 => 0; public float YMax10E8 => 0;
        public EnbClientGameObject? FindObject(uint id) => null;
    }

    [Fact]
    public void ClassFiveMakesTheSpiralSeekEffect()
    {
        EnbReadFiles.Basset = EnbRetailIniDocument.Parse("[BASE-12]\nNULLOBJECT=1\n");
        EnbEffectFactory.EffectDefinitionIni = default;
        EnbEffectFactory.FileFactory = new EnbIniTestDocs.TextFiles(Ini);
        try
        {
            var e = Assert.IsType<EnbSpiralSeekEffect>(
                EnbEffectFactory.CreateEffectFromDefinition(80, 7, 0, 1000, null, 1f, [0f, 0f, 0f], 1f, -1, false));
            Assert.Equal((2000u, 1f / 2000f), (e.Duration, e.InverseDuration));
            Assert.Equal(3f, e.SpiralRadius);
            Assert.Equal(1000f * BitConverter.UInt32BitsToSingle(0x3BCDE32E), e.SpinRate);
            Assert.Equal(0x100u | 0x8000u, e.Flags & 0xC180u);
        }
        finally
        {
            EnbEffectFactory.FileFactory = null;
        }
    }

    [Fact]
    public void WithoutARadiusItMovesStraight()
    {
        var e = new EnbSpiralSeekEffect(new Client(1500), 1, 1000, 1000, 0, new EnbNullRenderObjClass("NULL"), 0f, 0.01f);
        e.SetTargetPoint(new Vector3(0f, 10f, 0f));
        e.Update();
        var p = e.GetPosition();
        // 006F0D40 in the asm order with the radius 0: A = B = 0, so a1 = a2 = c1 = c2 = 0 and p = M_i1 * (L * f) + M_i4.
        // f = FILD 500 * (1 / FILD 1000) rounded once; L = FSQRT(100) = 10. 0082ECB0 of d = (0, 10, 0): k = 00447C40(100),
        // the X column (0 * k, 10 * k, 0 * k); so p = (0, (10 * k) * (L * f), 0).
        float f = EnbX87.MulU32(500, EnbX87.DivByU32(1f, 1000));
        float uy = 10f * EnbCollisionMath.InvSqrt(100f);
        Assert.Equal(0f, p.X);
        Assert.Equal(uy * (10f * f), p.Y);
        Assert.Equal(0f, p.Z);
    }

    [Fact]
    public void HalfwayItIsOneRadiusOffTheLine()
    {
        // f = 0.5: A = (0.5 - 0.25) * r * 4 = r, B = 0; the offset is A * (s, c) across the line's Y / Z columns.
        var e = new EnbSpiralSeekEffect(new Client(1500), 1, 1000, 1000, 0, new EnbNullRenderObjClass("NULL"), 2f, 0.003f);
        e.SetTargetPoint(new Vector3(10f, 0f, 0f));
        e.Update();
        var p = e.GetPosition();
        // 006F0D40 in the asm order on d = (10, 0, 0): f = FILD 500 * (1 / FILD 1000), w = FILD 1000 * 0.003f (each one
        // rounding); s = FSIN(w * f) stored as float, c = FCOS(w * f) unrounded; A = ((f - f*f) * 2) * 4; a1 = A * s,
        // a2 = A * c rounded once. 0082ECB0: ux = 10 * 00447C40(100), the Y column (0, ux * 00447C40(ux * ux), 0) = (0, b,
        // 0), the Z column (0, 0, b * ux). p = ((M_i3 * a2 + M_i2 * a1) + M_i1 * (L * f)) + M_i4 with L = 10.
        float f = EnbX87.MulU32(500, EnbX87.DivByU32(1f, 1000));
        float w = EnbX87.MulU32(1000, 0.003f);
        float arg = w * f;
        float s = (float)Math.Sin(arg);
        double c = Math.Cos(arg);
        float a = (f - f * f) * 2f * 4f;
        float a1 = a * s;
        float a2 = EnbX87.MulToFloat(a, c);
        float ux = 10f * EnbCollisionMath.InvSqrt(100f);
        float b = ux * EnbCollisionMath.InvSqrt(ux * ux);
        Assert.Equal(ux * (10f * f), p.X);
        Assert.Equal(b * a1, p.Y);
        Assert.Equal(b * ux * a2, p.Z);
    }

    [Fact]
    public void SetDurationKeepsTheInverse()
    {
        var e = new EnbSpiralSeekEffect(new Client(0), 1, 0, 1000, 0, new EnbNullRenderObjClass("NULL"), 0f, 0f);
        e.SetDuration(4000);
        Assert.Equal((4000u, 1f / 4000f), (e.Duration, e.InverseDuration));
    }
}
