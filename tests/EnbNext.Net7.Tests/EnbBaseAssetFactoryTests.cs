using System.Numerics;
using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

// It swaps the static EnbW3DAssetManager.Instance: the shared-globals collection runs it apart from the installed land / MainView tests.
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbBaseAssetFactoryTests : IDisposable
{
    private readonly EnbW3DAssetManager? _saved = EnbW3DAssetManager.Instance;
    private readonly bool _savedFix = EnbMeshModelClass.PriGradientFix;
    private static readonly float[] Neutral = [0f, 0f, 0f];

    // The game's asset manager (ENBAssetManager 00AEA5C8): 006F51D0 creates through its vt+0x78 0048B220.
    public EnbBaseAssetFactoryTests() => EnbW3DAssetManager.Instance = new EnbGameAssetManager();

    public void Dispose()
    {
        EnbW3DAssetManager.Instance = _saved;
        EnbMeshModelClass.PriGradientFix = _savedFix;
    }

    private static EnbRenderObjClass? Create(string ini, int id, float scale = 1f, float[]? hsv = null)
        => EnbBaseAssetRenderObjectFactory.CreateBaseAssetRenderObjectFromConfig(EnbRetailIniDocument.Parse(ini), id, null, scale, hsv ?? Neutral);

    [Fact]
    public void MinusOneAndNullObjectGiveTheNullObject()
    {
        var a = Assert.IsType<EnbNullRenderObjClass>(Create("", -1));
        Assert.Equal("NULL", a.Name);
        Assert.IsType<EnbNullRenderObjClass>(Create("[BASE-3]\nNULLOBJECT=1\n", 3));
    }

    [Fact]
    public void MissingSectionsRslWithoutContextAndUnknownEntries()
    {
        // vt+0x14("missing") with no prototype gives null here; a section with none of the keys gives null too.
        Assert.Null(Create("[BASE-1]\nFOO=1\n", 2));
        Assert.Null(Create("[BASE-1]\nRSLID=4\n", 1));
        Assert.Null(Create("[BASE-1]\nFOO=1\n", 1));
    }

    [Fact]
    public void OverbrightOffClearsBfae52()
    {
        EnbMeshModelClass.PriGradientFix = true;
        Create("[BASE-1]\nOverbrightOff=1\n", 1);
        Assert.False(EnbMeshModelClass.PriGradientFix);
    }

    [Fact]
    public void TheModelBranchRetriesAfterLoadingAndLogsTheMiss()
    {
        var log = new List<(int, string)>();
        using var heard = EnbTestReports.Hear(EnbTestReports.BaseAsset, (line, text) => log.Add((line, text)));
        Assert.Null(Create("[BASE-1]\nFILE=ship.w3d\nNAME=SHIP\n", 1));
        Assert.Equal([(0x3A7, "00B93C70 SHIP")], log);
        // A scale or HSV away from neutral goes through 0048B220's variant create: no model, none made.
        Assert.Null(Create("[BASE-1]\nFILE=ship.w3d\nNAME=SHIP\n", 1, 2f));
        Assert.Null(Create("[BASE-1]\nFILE=ship.w3d\nNAME=SHIP\n", 1, 1f, [0f, 0.5f, 0f]));
    }

    [Fact]
    public void TheWidthBranchBuildsTheSegmentLine()
    {
        var line = Assert.IsType<EnbSegmentedLineClass>(Create(
            "[BASE-9]\nWidth=2\nShader=2\nColor=0.5,1,1\nOpacity=1\nUVMode=1\nUVTile=300\nUVRate=10,20\nSubDivs=9\nNoise=-1.5\nFreeze=1\nPoint0=1,2,3\nPoint1=4,5,6\nPoint2=7,8,9\n",
            9, 2f));
        Assert.Equal(0x1C, line.GetClassId());
        Assert.Equal(1, line.RefCount);
        Assert.Equal([new Vector3(2, 4, 6), new Vector3(8, 10, 12), new Vector3(14, 16, 18)], line.PointLocations.Entries.ToArray());
        var r = line.LineRenderer;
        Assert.Equal(4f, r.Width);
        // Preset C01174 (0x980B3) with a channel below 0.9961: (shader & ~0x1800) | 0x400.
        Assert.Equal((0x980B3u & 0xFFFFE7FF) | 0x400, r.Shader);
        float[] rgb = [0.5f, 1f, 1f];
        EnbHslAdjust.ApplyHslColorAdjustment(rgb, Neutral);
        Assert.Equal(new Vector3(rgb[0], rgb[1], rgb[2]), r.Color);
        Assert.Equal((1f, 3f, 256f, 7u), (r.Opacity, r.NoiseAmplitude, r.TextureTileFactor, line.SubdivisionLevel));
        Assert.Equal(new Vector2(10f * 0.001f, 20f * 0.001f), r.UVOffsetDeltaPerMS);
        Assert.Equal(0x02000003u, r.Bits);
        Assert.Null(r.Texture);

        var white = Assert.IsType<EnbSegmentedLineClass>(Create("[BASE-9]\nWidth=-1\nShader=9\nPoint0=1,1,1\n", 9));
        Assert.Equal(0x8441Bu & 0xFFFFE3FF, white.LineRenderer.Shader);
        Assert.Equal(0f, white.LineRenderer.Width);
        // One point: asserted, then two zero points.
        Assert.Equal([Vector3.Zero, Vector3.Zero], white.PointLocations.Entries.ToArray());
        Assert.Equal(1u, white.LineRenderer.Bits);
        // 004983A0: UVMode outside 0..2 leaves iStack_3F0 0.
        Assert.IsType<EnbSegmentedLineClass>(Create("[BASE-9]\nWidth=1\nUVMode=3\n", 9));
        // 009CBDE0 scans two numbers: the third word keeps what the call left there (the default's address word, 0).
        var shortColor = Assert.IsType<EnbSegmentedLineClass>(Create("[BASE-9]\nWidth=1\nColor=1,1\n", 9));
        float[] partial = [1f, 1f, 0f];
        EnbHslAdjust.ApplyHslColorAdjustment(partial, Neutral);
        Assert.Equal(new Vector3(partial[0], partial[1], partial[2]), shortColor.LineRenderer.Color);
    }
}
