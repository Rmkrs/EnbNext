using System.Numerics;
using EnbNext.Engine;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>The text element's Render 006D8270 (vt+0x24 of 00AFECB4, x87 traced off the raw): the state gate, the SortLevel
/// assert, the static-sort admission, the glyph build, the world cache with the translation snapped to the display's pixel
/// grid, the model's Render and the translation put back.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbInterfaceTextRenderTests : IDisposable
{
    private readonly EnbStaticSortListClass? _savedList = EnbWW3D.StaticSortList;
    private readonly bool _savedAdmission = EnbWW3D.StaticSortAdmissionEnabled;
    private readonly EnbRetailReport.DiagnosticQueue? _savedQueue = EnbRetailReport.DiagnosticManager;
    private readonly List<(uint File, int Line)> _reports = [];
    private readonly EnbInterfaceTextTestSetup _text = new();

    public EnbInterfaceTextRenderTests()
    {
        EnbDynamicVBAccess.ReleaseGlobalBuffers();
        EnbDynamicIBAccess.GpuBuffer = null;
        EnbDynamicIBAccess.GpuCapacity = 5000;
        EnbDynamicIBAccess.GpuCursor = 0;
        EnbDynamicIBAccess.GpuInUse = false;
        EnbDynamicIBAccess.StagingBuffer = null;
        EnbDynamicIBAccess.StagingCapacity = 0;
        EnbDynamicIBAccess.StagingCursor = 0;
        EnbWW3D.StaticSortAdmissionEnabled = false;
        EnbRetailReport.DiagnosticManager = (_, _, file, line, _, _) => _reports.Add((file, line));
    }

    public void Dispose()
    {
        EnbRetailReport.DiagnosticManager = _savedQueue;
        EnbWW3D.StaticSortAdmissionEnabled = _savedAdmission;
        EnbWW3D.StaticSortList = _savedList;
        EnbDynamicVBAccess.ReleaseGlobalBuffers();
        EnbDynamicIBAccess.GpuBuffer = null;
        _text.Dispose();
    }

    private string[] Draws() => ((RecordingDX8Device)_text.Dx8.Device).Calls
        .Where(call => call.StartsWith("DrawIndexedPrimitive", StringComparison.Ordinal)).ToArray();

    private static float Snap(float v, float scale, float s)
    {
        // 006D8335..006D8462: the scale (above 1.0f only), the pixel size s = 640 / W or 480 / H, the CRT floor of the
        // quotient plus the double 0.5 rounded to 24 bits, times s, divided by the scale again.
        if (scale > 1f) v *= scale;
        float q = v / s;
        float r = (float)(Math.Floor(q) + 0.5);
        float w = r * s;
        if (scale > 1f) w /= scale;
        return w;
    }

    [Fact]
    public void AStateAboveTwoOnlyClearsTheRebuildByte()
    {
        var o = _text.Element("HI");
        o.Byte4C4 = 1;
        o.Field440 = 3;
        o.Byte4C5 = 0;
        var info = new EnbRenderInfoClass(new EnbCameraClass());
        o.Render(ref info);
        Assert.Equal(0, o.Byte4C4);
        // The glyph build did not run (it would make the quads current again).
        Assert.Equal(0, o.Byte4C5);
        Assert.Empty(Draws());
    }

    [Fact]
    public void ASortLevelOnASortingModelIsReportedAndAdmissionQueuesTheText()
    {
        EnbWW3D.StaticSortList = new EnbStaticSortList();
        EnbWW3D.StaticSortAdmissionEnabled = true;
        var o = _text.Element("HI");
        o.SetStaticSortLevel(3);
        o.Model!.Bits |= (EnbMeshModelBits)0x10;
        o.Byte4C5 = 0;
        var info = new EnbRenderInfoClass(new EnbCameraClass());
        o.Render(ref info);
        Assert.Equal([(0x00B92828u, 0x392)], _reports);
        Assert.Equal([o], ((EnbStaticSortList)EnbWW3D.StaticSortList!).Buckets[3].Items());
        Assert.Equal(0, o.Byte4C5);
        Assert.Empty(Draws());
    }

    [Fact]
    public void TheWorldTakesTheTranslationSnappedToTheDisplayPixelsAndTheTranslationIsPutBack()
    {
        var o = _text.Element("HI");
        o.Transform.M12 = 0.25f;
        o.Transform.M14 = 123.37f;
        o.Transform.M24 = -45.61f;
        o.Transform.M34 = 2f;
        o.Field4DC = 2f;
        o.Field4E0 = 0.5f;
        var info = new EnbRenderInfoClass(new EnbCameraClass());
        o.Render(ref info);
        Assert.Empty(_reports);
        Assert.NotEmpty(Draws());
        var w = _text.Dx8.World;
        float sx = 640f / 800f, sy = 480f / 600f;
        Assert.Equal(Snap(123.37f, 2f, sx), w.M41);
        Assert.Equal(123.4f, w.M41, 4);
        Assert.Equal(Snap(-45.61f, 0.5f, sy), w.M42);
        Assert.Equal(-46f, w.M42);
        Assert.Equal(BitConverter.Int32BitsToSingle(0x3A83126F), w.M43);
        Assert.Equal(1f, w.M44);
        // Rows into columns; column 4 is (0, 0, 0).
        Assert.Equal(0.25f, w.M21);
        Assert.Equal(0f, w.M12);
        Assert.Equal(new Vector3(0f, 0f, 0f), new Vector3(w.M14, w.M24, w.M34));
        Assert.Equal(new Vector3(123.37f, -45.61f, 2f), new Vector3(o.Transform.M14, o.Transform.M24, o.Transform.M34));
        Assert.Equal(0, o.Byte4C4);
    }

    [Fact]
    public void HiddenOrNotYetDueDrawsNothingButTheGlyphBuildRuns()
    {
        var o = _text.Element("HI");
        o.SetHidden(true);
        o.Byte4C5 = 0;
        var info = new EnbRenderInfoClass(new EnbCameraClass());
        o.Render(ref info);
        Assert.Empty(Draws());
        Assert.Equal(1, o.Byte4C5);

        o = _text.Element("HI");
        o.Field26C = 1000;
        o.Transform.M14 = 7.5f;
        o.Render(ref info);
        Assert.Empty(Draws());
        Assert.Equal(7.5f, o.Transform.M14);
    }
}
