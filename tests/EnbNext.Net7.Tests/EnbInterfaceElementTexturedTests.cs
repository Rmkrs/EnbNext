using System.Numerics;
using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The textured quad factories 0051A190 / 0051E3D0 on the walled UI element 00976320.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbInterfaceElementTexturedTests : IDisposable
{
    private readonly EnbRetailReport.DiagnosticQueue? _savedQueue = EnbRetailReport.DiagnosticManager;
    private readonly List<(uint File, int Line)> _reports = [];

    public EnbInterfaceElementTexturedTests()
    {
        EnbRetailReport.DiagnosticManager = (_, _, file, line, _, _) => _reports.Add((file, line));
    }

    public void Dispose() => EnbRetailReport.DiagnosticManager = _savedQueue;

    private static EnbTextureClass Texture()
        => EnbTextureClass.CreateBlank(EnbMainViewOptionsApplyTests.Dx8(), 8, 8, 2, 1, 0, false);

    private static Vector3 P(EnbInterfaceElementRenderObj e, int i) => e.Model!.Positions![i];

    [Fact]
    public void TheQuadIsCentredWithTruncatedHalfSizesAndTheTextureOnPassZero()
    {
        var texture = Texture();
        var e = EnbTexturedQuadFactory.Create0051A190(texture, new Vector2(7.9f, -5f))!;
        Assert.Equal(4, e.FieldE0);
        Assert.Equal(2, e.NumPolys);
        Assert.Equal(0, e.FieldE4);
        // w = trunc(3.95) = 3, h = trunc(-2.5) = -2.
        Assert.Equal(new Vector3(-3f, 2f, 0f), P(e, 0));
        Assert.Equal(new Vector3(3f, 2f, 0f), P(e, 1));
        Assert.Equal(new Vector3(-3f, -2f, 0f), P(e, 2));
        Assert.Equal(new Vector3(3f, -2f, 0f), P(e, 3));
        var uv = e.Model!.Material!.UVArrays[0]!;
        Assert.Equal(new Vector2(0f, 1f), uv[0]);
        Assert.Equal(new Vector2(1f, 1f), uv[1]);
        Assert.Equal(new Vector2(0f, 0f), uv[2]);
        Assert.Equal(new Vector2(1f, 0f), uv[3]);
        Assert.Equal(EnbTexturedQuadFactory.PresetShaderC01180, e.Model!.Material!.Shaders[0]);
        Assert.Same(texture, e.Model!.Material!.Textures[0]);
        Assert.Equal(1, e.RefCount);
        Assert.Empty(_reports);
    }

    [Fact]
    public void BothFactoriesBuildTheSameQuad()
    {
        var a = EnbTexturedQuadFactory.Create0051A190(Texture(), new Vector2(16f, 8f))!;
        var b = EnbTexturedQuadFactory.Create0051E3D0(Texture(), new Vector2(16f, 8f))!;
        for (int i = 0; i < 4; i++) Assert.Equal(P(a, i), P(b, i));
        Assert.Equal(new Vector3(-8f, -4f, 0f), P(a, 0));
    }

    [Fact]
    public void ANullTextureReportsWithTheFactorysLineAndGivesNull()
    {
        Assert.Null(EnbTexturedQuadFactory.Create0051A190(null, Vector2.One));
        Assert.Null(EnbTexturedQuadFactory.Create0051E3D0(null, Vector2.One));
        Assert.Equal([(EnbTexturedQuadFactory.ReportFile0051A190, 0x53), (EnbTexturedQuadFactory.ReportFile0051E3D0, 0x7C)],
            _reports);
    }
}
