using EnbNext.Assets;

namespace EnbNext.RetailRender.Tests;

public sealed class EnbLandLoadTests
{
    private static TestFileFactory MemoryFiles(Dictionary<string, byte[]> files)
    {
        var factory = new TestFileFactory();
        foreach (var (name, bytes) in files) factory.Files[name] = new ByteFile(bytes);
        return factory;
    }

    private static byte[] Text(string s) => System.Text.Encoding.Latin1.GetBytes(s);

    [Fact]
    public void Log2RoundsUpWhenMoreThanOneBitIsSet()
    {
        Assert.Equal(0, EnbLandHeightField.Log2(0));
        Assert.Equal(0, EnbLandHeightField.Log2(1));
        Assert.Equal(8, EnbLandHeightField.Log2(256));
        Assert.Equal(9, EnbLandHeightField.Log2(257));
    }

    [Fact]
    public void ThePgmIsFlippedScaledAndInterpolated()
    {
        var files = MemoryFiles(new()
        {
            ["l.ini"] = Text("[HEIGHTMAP]\nHSCALE=8\nVSCALE=40\nHEIGHT_MAP=h.pgm\n"),
            ["h.pgm"] = Text("P2\n# c\n2 2\n255\n10 20\n30 40\n"),
        });
        var field = EnbLandHeightField.Load(files, "l.ini", 2048)!;
        Assert.Equal(2u, field.Size);
        Assert.Equal((ushort)40, field.MaxHeight);
        Assert.Equal(new ushort[] { 30, 40, 10, 20 }, field.Heights);
        Assert.Equal(4f, field.ScaleX);
        Assert.Equal(1f, field.ScaleZ);
        Assert.Equal(1u, field.Half);
        Assert.Equal(1, field.Shift);
        // (0, 0) -> grid (1, 1): fx = fy = 1, dx = dy = 0 -> the else branch: a = h(1,1) = 20.
        Assert.Equal(20f, field.HeightAt(0f, 0f));
        // (2, 0) -> fx = 1.5 -> floor 1, dx = 0.5, dy = 0 -> the else branch: a = h(1,1) = 20, b = h(0,0) = 30,
        // c = h(0,1) = 10: ((20 - 10) * (1 - 0.5) + (30 - 10) * 0) + 10.
        Assert.Equal(15f, field.HeightAt(2f, 0f));
        // 00A26D75 rounds down, not to nearest.
        Assert.Equal(2.0, EnbX87.CrtFloor(2.5));
        Assert.Equal(-1.0, EnbX87.CrtFloor(-0.5));
        Assert.Null(EnbLandHeightField.Load(files, "missing.ini", 2048));
    }

    [Fact]
    public void ThePgmIsBoxDownsampledToTheMaximumSize()
    {
        var files = MemoryFiles(new()
        {
            ["l.ini"] = Text("[HEIGHTMAP]\nHEIGHT_MAP=h.pgm\nFLIP_PGM=FALSE\n"),
            ["h.pgm"] = Text("P2 4 4 255 1 2 3 4 5 6 7 8 9 10 11 12 13 14 15 16"),
        });
        var field = EnbLandHeightField.Load(files, "l.ini", 2)!;
        Assert.Equal(2u, field.Size);
        Assert.Equal(4, field.Count);
        Assert.Equal((ushort)16, field.MaxHeight);
        Assert.Equal(new ushort[] { 3, 5, 11, 13 }, field.Heights);
        Assert.Equal(1u, field.Mask);
    }

    [Fact]
    public void TheDecorationFileReadsNamesAndPlacements()
    {
        var files = MemoryFiles(new()
        {
            ["l.ini"] = Text("[HEIGHTMAP]\nHEIGHT_MAP=h.pgm\n"),
            ["h.pgm"] = Text("P2 2 2 255 7 7 7 7"),
        });
        var field = EnbLandHeightField.Load(files, "l.ini", 2048)!;
        var dcb = new MemoryStream();
        var w = new BinaryWriter(dcb);
        w.Write(0xDEC0DEC0u);
        w.Write(1u);
        var name = new byte[32];
        "TDTREE01A"u8.CopyTo(name);
        w.Write(name);
        w.Write(2u);
        foreach (byte proto in new byte[] { 1, 2 })
        {
            w.Write((uint)proto | 0xAB00u);
            w.Write(0f); w.Write(0f); w.Write(0f); w.Write(1f);
            w.Write(0.25f); w.Write(-0.25f); w.Write(3.5f);
        }
        files = MemoryFiles(new() { ["d.dcb"] = dcb.ToArray() });
        var names = new EnbStdVector<string>();
        var placements = new EnbNext.RetailMath.EnbHeapVector<EnbLandDecorationPlacement>();
        EnbLandDecorationFile.Load(field, files, "d.dcb", names, ref placements);
        Assert.Equal(["TDTREE01A"], names.Items());
        Assert.Equal(2, placements.Count);
        Assert.Equal(1, placements[0].Prototype);
        Assert.Equal(0, placements[1].Prototype);
        Assert.Equal(0.25f, placements[0].Transform.M14);
        Assert.Equal(-0.25f, placements[0].Transform.M24);
        Assert.Equal(field.HeightAt(0.25f, -0.25f), placements[0].Transform.M34);
        Assert.Equal(3.5f, placements[0].Extra);
        names.Tidy();
        placements.Destruct();
        EnbLandDecorationFile.Load(null, files, "d.dcb", names, ref placements);
        Assert.Empty(names.Items());
    }

    [InstalledRetailFact]
    public void AnInstalledSectorsHeightFieldAndDecorationsLoad()
    {
        var paths = EnbInstalledAssetLocator.TryLocate()!;
        var catalog = EnbMixResourceCatalog.LoadRetailPackages(paths.MixFilesDirectory)!;
        var files = new EnbRetailFileFactory(new EnbRetailFileResolver(Path.GetDirectoryName(paths.ClientExecutablePath)!, catalog));
        var field = EnbLandHeightField.Load(files, "land1493.ini", 2048);
        Assert.NotNull(field);
        Assert.Equal("zwiehander_256.pgm", field!.HeightMapName);
        Assert.True(field.Size is 256 or 257);
        Assert.Equal(50000f / (float)field.Size, field.ScaleX);
        Assert.True(field.Wrapping == false);
        var names = new EnbStdVector<string>();
        var placements = new EnbNext.RetailMath.EnbHeapVector<EnbLandDecorationPlacement>();
        EnbLandDecorationFile.Load(field, files, "land1493.dcb", names, ref placements);
        Assert.NotEmpty(names.Items());
        Assert.NotEmpty(placements.Items());
        Assert.All(placements.Items(), p => Assert.InRange(p.Prototype, 0, names.Count));
        Assert.All(placements.Items(), p => Assert.Equal(field.HeightAt(p.Transform.M14, p.Transform.M24), p.Transform.M34));
    }
}
