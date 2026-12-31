namespace EnbNext.RetailRender.Tests;

/// <summary>Every colour pack loads FLDCW 0xC00 before its FMULs, and the device destroy releases in 00921DA0's
/// order.</summary>
[Collection("RetailRenderStatics")]
public sealed class EnbCrtMathPart2Tests
{
    private static readonly float Above1 = BitConverter.Int32BitsToSingle(0x3F810101);

    [Fact]
    public void TheDazzlePackMultipliesUnderChop()
    {
        // 0096A53B / 0096D39C / 0096D6A4 load the chop word before FMUL 255: the clamp keeps 1.0, so only a value just
        // below 1 shows the cut (0.99999994 * 255 = 254.99998, FISTP chop 254).
        Assert.Equal(0xFFFEFEFEu, EnbDazzleRender.PackColour(0.99999994f, 0.99999994f, 0.99999994f));
        Assert.Equal(256, EnbHslAdjust.Chop255(Above1));
    }

    [Fact]
    public void TheDestroyReleasesThePointGroupsPresetsAndBoxAfterTheLoader()
    {
        var dx8 = new EnbDX8Wrapper(new RecordingDX8Device()) { Caps = TestCaps.Make(stages: 2) };
        var point = new EnbVertexMaterialClass();
        var preset = new EnbVertexMaterialClass();
        var box = new EnbVertexMaterialClass();
        EnbPointGroupClass.PointMaterial = point;
        EnbVertexMaterialPresets.Presets[0] = preset;
        EnbBoxRenderObjClass.BoxMaterial = box;
        EnbTextureLoader.Start();
        // 00984820 comes behind the loader too.
        var (saved, sorter) = (EnbWW3D.SortingRenderer, new EnbSortingRenderer());
        sorter.TriangleRecords.Resize(4);
        EnbWW3D.SortingRenderer = sorter;
        try { dx8.OnDeviceDestroyed(); }
        finally { EnbWW3D.SortingRenderer = saved; }
        Assert.Equal(0, sorter.TriangleRecords.Size);
        Assert.False(EnbTextureLoader.LoaderThread.Running);
        Assert.Null(EnbPointGroupClass.PointMaterial);
        Assert.Null(EnbVertexMaterialPresets.Presets[0]);
        Assert.Null(EnbBoxRenderObjClass.BoxMaterial);
        Assert.Equal(0, point.RefCount);
        Assert.Equal(0, preset.RefCount);
        Assert.Equal(0, box.RefCount);
        Assert.Null(dx8.Caps);
    }
}
