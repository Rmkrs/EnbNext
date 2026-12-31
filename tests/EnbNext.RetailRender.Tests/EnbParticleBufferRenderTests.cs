using System.Numerics;
using EnbNext.RetailRender;
using Xunit;

namespace EnbNext.RetailRender.Tests;

[Collection("RetailRenderStatics")]
public sealed class EnbParticleBufferRenderTests : IDisposable
{
    private readonly EnbW3DAssetManager? _saved = EnbW3DAssetManager.Instance;
    private readonly EnbDX8Wrapper _dx8 = new(new RecordingDX8Device()) { Caps = TestCaps.Make(), TextureClock = 1000 };

    public EnbParticleBufferRenderTests() => EnbW3DAssetManager.Instance = new EnbW3DAssetManager { Dx8 = _dx8 };

    public void Dispose() => EnbW3DAssetManager.Instance = _saved;

    private static EnbParticleProperty<float> F(float start) => new() { Start = start };

    private static EnbParticleBufferClass Make(int mode = 0, int maxNum = 32) =>
        new(null, maxNum, new EnbParticleProperty<Vector3> { Start = Vector3.One }, F(1f), F(1f), F(0f), 0f, F(0f), F(0f),
            Vector3.Zero, 1f, null, 0, false, mode, 2, mode == 2 ? EnbParticleLineProperties.Default : null);

    [Fact]
    public void ActivePointTableKeepsTheRankedSlots()
    {
        var b = Make();
        b.LodLevel = 5;
        (b.Start, b.End, b.NonNewNum) = (30, 2, 4);
        int count = 0;
        var table = b.FillActivePointTable(ref count);
        Assert.Equal(b.APT, table);
        Assert.Equal(2, count);
        Assert.Equal(0, table![0]);
        Assert.Equal(31, table[1]);

        (b.Start, b.End) = (4, 8);
        count = 1;
        b.FillActivePointTable(ref count);
        Assert.Equal(2, count);
        Assert.Equal(5, table[1]);

        b.LodLevel = 0;
        b.NonNewNum = 32;
        count = 9;
        Assert.True(b.FillActivePointTable(ref count).IsNull);
        Assert.Equal(32, count);
    }

    [Fact]
    public void ColorBufferGathersAndClamps()
    {
        var b = Make(maxNum: 2);
        b.Color = EnbShareBuffer<Vector3>.MakeZeroed(2);
        b.Color[0] = new Vector3(2f, 0.5f, -1f);
        b.Alpha = default;
        b.UpdateColorBuffer();
        Assert.Equal(new Vector4(1f, 0.5f, 0f, 1f), b.Buffer1DC[0]);

        b.Color = default;
        b.Alpha = EnbShareBuffer<float>.MakeZeroed(2);
        b.Alpha[1] = float.NaN;
        b.UpdateColorBuffer();
        Assert.Equal(new Vector4(1f, 1f, 1f, 0f), b.Buffer1DC[1]);

        b.Alpha = default;
        b.UpdateColorBuffer();
        Assert.True(b.Buffer1DC.IsNull);
    }

    [Fact]
    public void RenderStepsTheParticlesBeforeTheModeTwoDrawOfNothing()
    {
        bool admission = EnbWW3D.StaticSortAdmissionEnabled;
        EnbWW3D.StaticSortAdmissionEnabled = false;
        try
        {
            var b = Make(mode: 2, maxNum: 4);
            _dx8.TextureClock = 1200;
            var ri79_22 = default(EnbRenderInfoClass);
            b.Render(ref ri79_22!);
            Assert.Equal(1200u, b.LastUpdateTime);
            Assert.True(b.BoundingBoxDirty);
        }
        finally
        {
            EnbWW3D.StaticSortAdmissionEnabled = admission;
        }
    }
}
