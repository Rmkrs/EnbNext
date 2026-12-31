using System.Numerics;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The bar2d.cpp bar 006B6900 (vtable 00AFE228) on the walled UI element 00976320, its Render 006B7820, its
/// copy 006B74D0, the accelerated fill 00498C10 / 00498D40 and MatrixApplyRotationB 00577940.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbInterfaceElementQuadTests : IDisposable
{
    private readonly EnbRetailReport.DiagnosticQueue? _savedQueue = EnbRetailReport.DiagnosticManager;
    private readonly List<(uint File, int Line)> _reports = [];

    public EnbInterfaceElementQuadTests()
    {
        EnbRetailReport.DiagnosticManager = (_, _, file, line, _, _) => _reports.Add((file, line));
    }

    public void Dispose() => EnbRetailReport.DiagnosticManager = _savedQueue;

    private static Vector3 P(EnbInterfaceElementRenderObj e, int i) => e.Model!.Positions![i];

    private static readonly Vector4 Black = new(0f, 0f, 0f, 1f);
    private static readonly Vector4 White = new(1f, 1f, 1f, 1f);

    [Fact]
    public void TheAcceleratorClearsResetsAndUpdatesTowardsItsTarget()
    {
        var acc = new EnbAccelerator { Active = true, Target = 3f, Rate = 4f, Current = 5f };
        acc.Clear();
        Assert.Equal((false, 0f, 0f, 0f), (acc.Active, acc.Target, acc.Rate, acc.Current));
        acc.Rate = 0.5f;
        acc.Reset(0.75f, false);
        Assert.Equal((false, 0.75f, 0.5f, 0.75f), (acc.Active, acc.Target, acc.Rate, acc.Current));
        acc.Reset(0.25f, true);
        Assert.Equal(0f, acc.Rate);
        acc.Active = true;
        acc.Target = 1f;
        acc.Rate = 0.001f;
        Assert.Equal(0.25f + 100f * 0.001f, acc.Update(100f));
        Assert.True(acc.Active);
        Assert.Equal(1f, acc.Update(10000f));
        Assert.False(acc.Active);
    }

    [Fact]
    public void ApplyRotationBRotatesEachRowsFirstTwoColumns()
    {
        var m = new EnbMatrix3D { M11 = 1f, M12 = 2f, M21 = 3f, M22 = 4f, M31 = 5f, M32 = 6f, M33 = 1f };
        float angle = BitConverter.Int32BitsToSingle(0x3FC90FDB);
        EnbMatrix3D.ApplyRotationB(ref m, angle);
        double c = Math.Cos(angle), s = Math.Sin(angle);
        Assert.Equal(EnbX87.MulToFloat(2f, s) + EnbX87.MulToFloat(1f, c), m.M11);
        Assert.Equal(EnbX87.MulToFloat(2f, c) - EnbX87.MulToFloat(1f, s), m.M12);
        Assert.Equal(EnbX87.MulToFloat(6f, s) + EnbX87.MulToFloat(5f, c), m.M31);
        Assert.Equal(1f, m.M33);
    }
}
