using System.Numerics;
using EnbNext.Assets;
using EnbNext.Engine;
using EnbNext.RetailRender;
using Xunit;

namespace EnbNext.Net7.Tests;

/// <summary>The star field items of MainView +0x134 (004829E0, 00481DB0, 00513700).</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbMainViewSceneItemTests
{
    private static T WithAssets<T>(Func<T> body)
    {
        var saved = EnbW3DAssetManager.Instance;
        EnbW3DAssetManager.Instance = new EnbW3DAssetManager();
        try { return body(); }
        finally { EnbW3DAssetManager.Instance = saved; }
    }

    private static EnbRetailIniDocument Ini(string text) => EnbRetailIniDocument.Parse(text.Replace("\n", "\r\n"));

    [Fact]
    public void AStarSectionFillsTheItemAsTheAsmDoes()
    {
        var ini = Ini("[STAR0005\\0]\nNumStars=3\nMinSize=1.0\nMaxSize=3.0\nTextureLog2Width=1\nPickRandomly=0\nQuads=1\n");
        var item = new EnbMainViewRenderItem();
        Assert.True(WithAssets(() => item.Load(ini, "STAR0005\\0")));
        var group = Assert.IsType<EnbPointGroupClass>(item.Owned);
        Assert.Equal(0x94033u | 7, group.Shader);
        Assert.Equal(1f, group.PointSize);
        Assert.Equal(Vector3.One, group.Color);
        Assert.Null(group.Texture);
        Assert.Equal(1, group.FrameLog2Width);
        Assert.Equal(1, group.PointMode);
        Assert.Equal(3, item.Cost);
        Assert.True(item.DoubleCost);
        Assert.Equal((1, 1, 1, 1, 1), (item.Positions.RefCount, item.Buffer08.RefCount, item.Sizes.RefCount, item.Shades.RefCount, item.Frames.RefCount));
        var p = item.Positions;
        // index 0: every coordinate 0, r = pow(0, 0.5) = 0, z = 1 - 0.
        Assert.Equal(new Vector3(0f, 0f, 100f), p[0]);
        // index 1: q = (1/2, 1/3, 1/5, 1/7, 1/11): z = 1 - (q1 + q1), r = sqrt((1 - q1) * q1), x = 2 r cos(pi).
        float q1 = 1f / 3f;
        Assert.Equal((1f - (q1 + q1)) * 100f, p[1].Z);
        Assert.Equal(-2f * MathF.Sqrt(2f / 9f) * 100f, p[1].X, 3);
        Assert.Equal(0f, p[1].Y, 3);
        // index 2: q0 = 1/4 (a quarter turn), q1 = 2/3.
        Assert.Equal(2f * MathF.Sqrt(2f / 9f) * 100f, p[2].Y, 3);
        Assert.Equal(0f, p[2].X, 3);
        Assert.Equal(new[] { 1f, 1f / 5f * 2f + 1f, 2f / 5f * 2f + 1f }, item.Sizes.ToArray());
        Assert.Equal(new byte[] { 0, 36, 72 }, item.Shades.ToArray());
        Assert.Equal(new byte[] { 0, 1, 2 }, item.Frames.ToArray());
        Assert.All(item.Buffer08.ToArray(), v => Assert.Equal(Vector3.Zero, v));
    }

    [Fact]
    public void HemisphereAndRandomFramesAndTheQmcOffset()
    {
        var ini = Ini("[S]\nNumStars=1\nHemisphere=1\nQMCOffset=1\nTextureLog2Width=9\n");
        var item = new EnbMainViewRenderItem();
        Assert.True(WithAssets(() => item.Load(ini, "S")));
        var p = item.Positions![0];
        Assert.Equal(1f / 3f * 100f, p.Z);
        Assert.Equal(-MathF.Sqrt(1f - 1f / 9f) * 100f, p.X, 3);
        // log2 9: the setter clamps to 4, the frame count uses 512 * 512; frame = __ftol(262144 * (1/11)) = 23831, low byte.
        Assert.Equal(4, item.Owned!.FrameLog2Width);
        Assert.Equal(unchecked((byte)23831), item.Frames![0]);
        Assert.False(item.DoubleCost);
        Assert.Equal(0, item.Owned.PointMode);
    }

    [Fact]
    public void AMissingSectionMakesNothing()
    {
        var item = new EnbMainViewRenderItem();
        Assert.False(WithAssets(() => item.Load(Ini("[A]\nNumStars=1\n"), "B")));
        Assert.False(WithAssets(() => item.Load(Ini("[A]\n"), "")));
        Assert.Null(item.Owned);
        Assert.True(Empty(item));
    }

    [Fact]
    public void TheSectorThenItsHundredThenTheDefaultsAreTried()
    {
        var list = new EnbMainViewItemListRenderObj(100);
        var ini = Ini("[STAR0123\\0]\nNumStars=2\n[STAR0123\\1]\nNumStars=3\nQuads=1\n[STAR0100\\0]\nNumStars=5\n[Default\\0]\nNumStars=7\n");
        WithAssets(() => { list.FillStars(ini, 123); return 0; });
        Assert.Equal(new[] { 2, 3 }, list.Items.Select(i => i!.Cost));
        Assert.Equal(2 + 3 * 2, list.Field9C);
        var list2 = new EnbMainViewItemListRenderObj(100);
        WithAssets(() => { list2.FillStars(ini, 150); return 0; });
        Assert.Equal(new[] { 5 }, list2.Items.Select(i => i!.Cost));
        var list3 = new EnbMainViewItemListRenderObj(100);
        WithAssets(() => { list3.FillStars(ini, 250); return 0; });
        Assert.Equal(new[] { 7 }, list3.Items.Select(i => i!.Cost));
        Assert.Equal(7, list3.Field9C);
    }

    [Fact]
    public unsafe void AnItemReadAgainAndOneWithoutStarsLeaveNothing()
    {
        uint Used() => EnbNext.RetailMath.EnbRetailHeap.GetGlobalMemoryAllocator()->GetUsedBlocks();
        uint before = Used();
        var item = new EnbMainViewRenderItem();
        Assert.True(WithAssets(() => item.Load(Ini("[S]\nNumStars=2\n"), "S")));
        Assert.True(WithAssets(() => item.Load(Ini("[S]\nNumStars=3\n"), "S")));
        Assert.Equal(3, item.Frames.Length);
        item.Destroy();
        Assert.Equal(before, Used());
        Assert.True(WithAssets(() => item.Load(Ini("[S]\nNumStars=-5\n"), "S")));
        Assert.Equal((-5, 0, false), (item.Cost, item.Positions.Length, item.Positions.IsNull));
        item.Destroy();
        Assert.Equal(before, Used());
    }

    [Fact]
    public void DestroyReleasesTheBuffersAndDeletesTheGroup()
    {
        var item = new EnbMainViewRenderItem();
        Assert.True(WithAssets(() => item.Load(Ini("[S]\nNumStars=2\n"), "S")));
        var group = item.Owned!;
        var (a, b, c, d, e) = (item.Positions, item.Buffer08, item.Sizes, item.Shades, item.Frames);
        a.AddRef();
        b.AddRef();
        c.AddRef();
        d.AddRef();
        e.AddRef();
        item.Destroy();
        Assert.True(group.Freed);
        Assert.Null(item.Owned);
        Assert.Equal((1, 1, 1, 1, 1), (a.RefCount, b.RefCount, c.RefCount, d.RefCount, e.RefCount));       // only the test has them now
        Assert.True(Empty(item));
        a.ReleaseRef();
        b.ReleaseRef();
        c.ReleaseRef();
        d.ReleaseRef();
        e.ReleaseRef();
    }

    private static bool Empty(EnbMainViewRenderItem item) => item.Positions.IsNull && item.Buffer08.IsNull && item.Sizes.IsNull && item.Shades.IsNull && item.Frames.IsNull;

    [Theory]
    [InlineData(4, 2)]
    [InlineData(100, 3)]
    [InlineData(-2, 3)]
    public void TheItemRenderTransformsAndHandsTheArraysOn(int budget, int count)
    {
        var item = new EnbMainViewRenderItem();
        Assert.True(WithAssets(() => item.Load(Ini("[S]\nNumStars=3\nQuads=1\n"), "S")));
        var camera = new EnbCameraClass();
        // a quarter turn about z and a translation: the view's rotation is used, its translation dropped.
        camera.SetTransform(new EnbMatrix3D { M12 = -1f, M21 = 1f, M33 = 1f, M14 = 10f, M24 = 20f, M34 = 30f });
        // PointGroupClass Render needs the DX8 wrapper, which this manager does not have.
        var ri125_105 = new EnbRenderInfoClass(camera);
        // 00954960 reads the DX8 wrapper through: none faults.
        Assert.Throws<NullReferenceException>(() => WithAssets<int>(() => { item.Render(ref ri125_105, budget); return 0; }));
        var group = item.Owned!;
        Assert.Equal(count, group.Count);
        Assert.Equal(item.Buffer08, group.Points);
        Assert.True(group.Colours.IsNull);
        Assert.True(group.Table.IsNull);
        Assert.Equal(item.Sizes, group.Sizes);
        Assert.Equal(item.Shades, group.Orientations);
        Assert.Equal(item.Frames, group.Frames);
        Assert.Equal(2, item.Buffer08.RefCount);
        var view = camera.View;
        for (int i = 0; i < 3; i++)
        {
            var p = item.Positions![i];
            var expected = i < count
                ? new Vector3(((view.M13 * p.Z + view.M12 * p.Y) + view.M11 * p.X), ((view.M23 * p.Z + view.M21 * p.X) + view.M22 * p.Y), ((view.M33 * p.Z + view.M31 * p.X) + view.M32 * p.Y))
                : Vector3.Zero;
            Assert.Equal(expected, item.Buffer08[i]);
        }
        Assert.Equal(new EnbMatrix3D { M11 = 1f, M22 = 1f, M33 = 1f }, EnbMainViewRenderItem.StaticIdentity);
    }

    [Fact]
    public void TheInstalledStarsIniLoadsItsSectorItems()
    {
        var paths = EnbInstalledAssetLocator.TryLocate()!;
        var catalog = EnbMixResourceCatalog.LoadRetailPackages(paths.MixFilesDirectory)!;
        var resolver = new EnbRetailFileResolver(Path.GetDirectoryName(paths.ClientExecutablePath)!, catalog);
        var files = new EnbRetailFileFactory(resolver);
        var ini = EnbRenderStateListStore.ReadIni(files, "stars.ini");
        Assert.NotNull(ini);
        var saved = EnbW3DAssetManager.Instance;
        var dx8 = new EnbDX8Wrapper(new EnbRetailStaticMeshesTests.CapsOnlyDevice());
        dx8.Caps = new EnbDX8Caps(new EnbRetailStaticMeshesTests.NoD3D8(), dx8, 0, default);
        EnbW3DAssetManager.Instance = new EnbW3DAssetManager { FileFactory = files, AutoLoad = true, Dx8 = dx8 };
        try
        {
            const int sector = 1060;
            int expected = 0;
            while (ini!.TryGetSection($"STAR{sector}\\{expected}", out _)) expected++;
            if (expected == 0) while (ini.TryGetSection($"STAR1000\\{expected}", out _)) expected++;
            if (expected == 0) while (ini.TryGetSection($"Default\\{expected}", out _)) expected++;
            Assert.True(expected > 0);
            var list = new EnbMainViewItemListRenderObj(100000);
            list.LoadStars(files, sector);
            Assert.Equal(expected, list.Items.Count);
            int sum = 0;
            foreach (var item in list.Items)
            {
                Assert.Equal(item!.Cost, item.Positions.Length);
                Assert.All(item.Positions.ToArray(), v => Assert.True(v.Length() <= 100.01f));
                sum += item.DoubleCost ? item.Cost * 2 : item.Cost;
            }
            Assert.Equal(sum, list.Field9C);
            // A second load destroys the first items.
            var first = list.Items[0]!.Owned!;
            list.LoadStars(files, sector);
            Assert.True(first.Freed);
            Assert.Equal(expected, list.Items.Count);
        }
        finally { EnbW3DAssetManager.Instance = saved; }
    }
}
