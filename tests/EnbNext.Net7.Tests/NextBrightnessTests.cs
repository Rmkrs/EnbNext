using EnbNext.App;
using EnbNext.Rendering;
using EnbNext.Rendering.OpenGL;
using EnbNext.RetailRender;
using EnbNext.RetailRender.Tests;

namespace EnbNext.Net7.Tests;

/// <summary>The brightness of the options (00926E80) in the last step before the picture is shown.</summary>
[Trait("Category", "RealDriver")]
[Collection(EnbRealDriverCollection.Name)]
public sealed class NextBrightnessTests(EnbRealDriver driver)
{
    private static byte[]? Table(EnbOpenGlDX8Device device, float gamma)
    {
        new EnbDX8Wrapper(device) { Caps = TestCaps.Make() }.SetGamma(gamma, 0f, 1f, true);
        return device.Brightness;
    }

    /// <summary>1.2 is what retail starts with, and what its options stand on; at 1.0 there is no step at all.</summary>
    [RealDriverFact]
    public void TheWholePictureGoesThroughTheRampOnceAndNothingIsDoneAtTheNeutralOne()
        => driver.Run(s =>
        {
            Assert.Null(Table(s.Device, 1f));
            var table = Table(s.Device, 1.2f)!;
            Assert.Equal((0, 80, 143, 254), (table[0], table[64], table[128], table[255]));
            uint Through(uint c) => 0xFF000000 | (uint)table[c >> 16 & 0xFF] << 16 | (uint)table[c >> 8 & 0xFF] << 8 | table[c & 0xFF];
            var step = new EnbOpenGlBrightness();
            for (int round = 0; round < 2; round++)
            {
                s.Device.Clear(7, 0xFF000000, 1f, 0);
                s.Rect(0, 0, 100, 50, .5f, 0xFF408010);
                s.Rect(s.Width - 60, s.Height - 30, s.Width, s.Height, .5f, 0xFFFFFFFF);
                var before = s.Window();
                s.Device.DrawPlain(s.Gl, gl => step.Draw(gl, s.Width, s.Height, table));
                s.CheckErrors("the brightness");
                var after = s.Window();
                foreach (var (x, y) in new[] { (0, 0), (99, 49), (100, 50), (300, 200), (s.Width - 60, s.Height - 30), (s.Width - 1, s.Height - 1) }) Assert.Equal(Through(before[x, y]), after[x, y] | 0xFF000000);
                Assert.Equal(Through(0xFF408010), after[50, 25] | 0xFF000000);
            }

            // A frame that does not clear the colours: what it does not draw over is no brighter than in the one before.
            for (int frame = 0; frame < 3; frame++)
            {
                s.Device.DrawPlain(s.Gl, step.PutBack);
                Assert.Equal(0xFF408010, s.Window()[50, 25] | 0xFF000000);
                s.Device.DrawPlain(s.Gl, gl => step.Draw(gl, s.Width, s.Height, table));
                Assert.Equal(Through(0xFF408010), s.Window()[50, 25] | 0xFF000000);
            }

            // What is drawn behind it is as it would be without it.
            s.Rect(10, 10, 20, 20, .4f, 0xFF123456);
            Assert.Equal(0xFF123456, s.Window()[15, 15] | 0xFF000000);
            Assert.Equal(5, step.Drawn);
            step.Deinitialize(s.Gl);
        });
}

/// <summary>Where it stands in the client's picture.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class NextBrightnessPlaceTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "enbnext-brightness-" + Guid.NewGuid().ToString("N"));

    public void Dispose() { if (Directory.Exists(_root)) Directory.Delete(_root, true); }

    [InstalledRetailFact(windowsOnly: true)]
    public void EachPictureOfTheClientGoesThroughItBeforeItIsShownAndNoneAtTheNeutralSetting() => EnbHostLoopTests.Alone(server =>
    {
        using var client = new EnbHostLoopTests.Client(_root, server);
        var seen = new List<int>();
        client.Surface.OnPresent = () => seen.Add(client.Host.Brightness.Drawn);
        int drawn = client.Host.Brightness.Drawn;
        client.Until(() => seen.Count >= 3, "three pictures");
        Assert.Equal([drawn + 1, drawn + 2, drawn + 3], seen.Take(3));
        EnbRetailHost.Current!.Dx8.SetGamma(1f, 0f, 1f, true);
        seen.Clear();
        drawn = client.Host.Brightness.Drawn;
        client.Until(() => seen.Count >= 3, "three more");
        Assert.All(seen, n => Assert.Equal(drawn, n));
        Assert.DoesNotContain(client.Told, l => l.Contains("brightness", StringComparison.Ordinal));
    });

    /// <summary>Retail's pictures of the screen have its own 1.3 only: the ramp the window is shown with is taken out of them.</summary>
    [Fact]
    public void APictureOfTheScreenIsNotMadeBrighterTwice()
    {
        byte[] plain = EnbScreenshotOutput.GammaLookup(), shown = [.. Enumerable.Range(0, 256).Select(static i => (byte)Math.Round(Math.Pow(i / 256d, 1 / 1.2) * 255))];
        byte[] taken = EnbScreenshotOutput.GammaLookup(shown);
        for (int i = 0; i < 256; i++) Assert.InRange(taken[shown[i]], plain[i] - 4, plain[i] + 4);
    }
}
