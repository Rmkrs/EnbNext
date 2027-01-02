using System.Numerics;
using System.Text;
using EnbNext.Rendering;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>Where the better graphics stand in MainView's frame.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class NextGraphicsPlaceTests
{
    private sealed class Watch : IEnbScenePicture
    {
        public readonly List<string> Seen = [];
        public bool Breaks;
        private static string Now => $"{(EnbWW3D.InRender ? "in" : "out")} {EnbWW3D.FrameCount}";
        public void Begin() => Seen.Add("begin " + Now);
        public void SceneDrawn()
        {
            Seen.Add("drawn " + Now);
            if (Breaks) throw new InvalidOperationException("a fault in the frame");
        }
        public void End() => Seen.Add("end " + Now);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AroundTheWholeFrameAndBetweenTheWorldAndTheInterface(bool byte10FA)
    {
        using var fixture = new EnbMainViewHostTests();
        var view = fixture.MakeView(byte10FA);
        Assert.Null(view.ScenePicture);
        var watch = new Watch();
        view.ScenePicture = watch;
        Assert.Equal(0, view.Render(false));
        Assert.Equal(["begin out 0", "drawn in 0", "end out 1"], watch.Seen);
    }

    [Fact]
    public void TheInitializingFrameIsRetails()
    {
        using var fixture = new EnbMainViewHostTests();
        var view = fixture.MakeView(false, byte1198: true);
        var watch = new Watch();
        view.ScenePicture = watch;
        Assert.Equal(0, view.Render(false));
        Assert.DoesNotContain(watch.Seen, s => s.StartsWith("begin", StringComparison.Ordinal) || s.StartsWith("end", StringComparison.Ordinal));
    }

    [Fact]
    public void AFrameWithAFaultEndsThePictureToo()
    {
        using var fixture = new EnbMainViewHostTests();
        var view = fixture.MakeView(true);
        var watch = new Watch { Breaks = true };
        view.ScenePicture = watch;
        Assert.Throws<InvalidOperationException>(() => view.Render(false));
        Assert.StartsWith("end", watch.Seen[^1], StringComparison.Ordinal);
        EnbWW3D.EndRender(true);
    }
}

/// <summary>Bloom, high dynamic range, supersampling and anisotropic filtering under the ported device, on the graphics card and a hidden window.</summary>
[Trait("Category", "RealDriver")]
[Collection(EnbRealDriverCollection.Name)]
public sealed class NextGraphicsTests(EnbRealDriver driver)
{
    private const uint White = 0xFFFFFFFF, Red = 0xFFFF0000, Green = 0xFF00FF00, Blue = 0xFF0000FF, Dark = 0xFF404040;
    private static readonly EnbEnhancedGraphicsOptions Off = new(false, true, true, true, true);
    private static readonly EnbEnhancedGraphicsOptions Nothing = new(true, false);
    private static readonly EnbEnhancedGraphicsOptions Large = new(true, false, Supersampling: true), Bloom = new(true, true), Hdr = new(true, false, Hdr: true),
        All = new(true, true, true, true, true), Sharp = new(true, false, AnisotropicFiltering: true);

    // One frame: the world, then the interface. What the window has at its end.
    private static Picture Frame(EnbRealScene s, EnbNextScenePicture? picture, Action world, Action? ui = null)
    {
        picture?.Begin();
        s.Device.Clear(7, 0xFF000000, 1f, 0);
        world();
        picture?.SceneDrawn();
        ui?.Invoke();
        picture?.End();
        s.CheckErrors("the frame");
        if (picture is not null) Assert.Null(picture.Failure);
        return s.Window();
    }

    // A world whose depth is another in each of these cells, and the interface over all of it, between the depths of its cells: what of that is seen says where each depth was taken from.
    private static void Cells(EnbRealScene s)
    {
        for (int i = 0; i < 48; i++) s.Rect(i % 8 * 80, i / 8 * 80, i % 8 * 80 + 80, i / 8 * 80 + 80, DepthOf(i), Dark);
    }

    private static float DepthOf(int cell) => .05f + cell * 29 % 48 * .019f;

    /// <summary>The first picture of a device made anew, and those after it for longer than the driver's own copy of a depth is wrong (0.2 seconds, NVIDIA).</summary>
    [RealDriverFact]
    public void TheDepthOfTheWorldComesFromItsPlaceInTheFirstPictureOfADeviceToo()
    {
        driver.OnWindow(window => window.RemakeDevice(window.AdapterLuid!.Value));
        driver.Run(s =>
        {
            var picture = new EnbNextScenePicture(s.Gl, s.Device);
            long start = System.Diagnostics.Stopwatch.GetTimestamp();
            for (int n = 0; n < 4 || System.Diagnostics.Stopwatch.GetElapsedTime(start).TotalMilliseconds < 600; n++)
            {
                picture.Options = (n & 3) switch { 0 => Large, 1 => All, 2 => new(true, false, Hdr: true, Supersampling: true), _ => new(true, true, Supersampling: true) };
                float over = .05f + (n * 7 % 47 + .5f) * .019f;
                var window = Frame(s, picture, () => Cells(s), () => s.Rect(0, 0, s.Width, s.Height, over, Red));
                for (int i = 0; i < 48; i++)
                    foreach (var (x, y) in new[] { (3, 3), (40, 40), (76, 76) })
                        Assert.True((window[i % 8 * 80 + x, i / 8 * 80 + y] == Red) == DepthOf(i) > over, $"picture {n}, cell {i} at {x}, {y}: {window[i % 8 * 80 + x, i / 8 * 80 + y]:X8}, its depth {DepthOf(i)}, over it {over}");
            }
            picture.Release();
        });
    }

    /// <summary>Of the four samples of a pixel it is the lower left one, as most of those the driver's copy has once it is right.</summary>
    [RealDriverFact]
    public void TheDepthOfAPixelIsThatOfItsLowerLeftSample()
        => driver.Run(s =>
        {
            var picture = new EnbNextScenePicture(s.Gl, s.Device) { Options = Large };
            // Four rects, each over one of the samples of its pixel, before the interface.
            var window = Frame(s, picture, () =>
            {
                for (int i = 0; i < 4; i++) s.Rect(100 + 10 * i + i % 2 * .5f - .5f, 100 + i / 2 * .5f - .5f, 100 + 10 * i + i % 2 * .5f, 100 + i / 2 * .5f, 0.2f, Dark);
            }, () => s.Rect(90, 90, 150, 110, 0.5f, Red));
            Assert.Equal([true, true, false, true], Enumerable.Range(0, 4).Select(i => window[100 + 10 * i, 100] == Red));
            picture.Release();
        });

    /// <summary>A frame that clears no depth begins with none all the same, whatever the one before it left set.</summary>
    [RealDriverFact]
    public void EachPictureBeginsWithoutADepth()
        => driver.Run(s =>
        {
            var picture = new EnbNextScenePicture(s.Gl, s.Device) { Options = Large };
            for (int n = 0; n < 3; n++)
            {
                picture.Begin();
                s.State(0xE, 1);
                s.Rect(100, 100, 200, 200, .9f - n * .1f, n == 1 ? Green : Dark);
                s.Rect(250, 100, 300, 200, .1f + n * .1f, n == 1 ? Green : Dark);
                s.State(0xE, 0);
                picture.SceneDrawn();
                picture.End();
                Assert.Null(picture.Failure);
                var window = s.Window();
                Assert.Equal((n == 1 ? Green : Dark, n == 1 ? Green : Dark), (window[150, 150], window[270, 150]));
            }
            s.State(0xE, 1);
            picture.Release();
        });

    /// <summary>With both the glow is there too: the copy of the depth leaves the colours on.</summary>
    [RealDriverFact]
    public void TheGlowIsThereWithSupersamplingToo()
        => driver.Run(s =>
        {
            var picture = new EnbNextScenePicture(s.Gl, s.Device);
            foreach (var options in new[] { Bloom, new EnbEnhancedGraphicsOptions(true, true, Supersampling: true) })
            {
                picture.Options = options;
                var window = Frame(s, picture, () => s.Rect(100, 100, 140, 140, 0.5f, White));
                Assert.True((window[144, 120] >> 8 & 0xFF) > 8, $"{options}: {window[144, 120]:X8}");
            }
            picture.Release();
        });

    [ThreadStatic] private static nint t_get;
    [ThreadStatic] private static int t_least;

    [System.Runtime.InteropServices.UnmanagedCallersOnly]
    private static unsafe void Limited(int name, int* value)
    {
        ((delegate* unmanaged<int, int*, void>)t_get)(name, value);
        if (name == t_least) *value = 1000;
    }

    /// <summary>A card whose textures, buffers or viewports are too small for twice the window.</summary>
    [RealDriverTheory]
    [InlineData(0x0D33)]
    [InlineData(0x84E8)]
    [InlineData(0x0D3A)]
    public unsafe void WhatTheCardCannotHoldIsNotMade(int limit)
        => driver.Run(s =>
        {
            (t_get, t_least) = (s.Gl.GetProcAddress("glGetIntegerv"), limit);
            var gl = new EnbNext.Rendering.OpenGL.EnbGlApi(s.Gl.ContextInfo.Version, name => name == "glGetIntegerv" ? (nint)(delegate* unmanaged<int, int*, void>)&Limited : s.Gl.GetProcAddress(name));
            var told = new List<string>();
            var picture = new EnbNextScenePicture(gl, s.Device) { Options = Large, Told = told.Add };
            for (int i = 0; i < 2; i++)
            {
                picture.Begin();
                s.Device.Clear(7, 0xFF000000, 1f, 0);
                World(s);
                picture.End();
                s.CheckErrors("the frame");
                Assert.Contains("exceeds", Assert.Single(told), StringComparison.Ordinal);
                Assert.False(picture.IsMade);
            }
        });

    /// <summary>What the world's last draw left set does not reach the copy, and no colour is written by it.</summary>
    [RealDriverFact]
    public void TheDepthIsBroughtDownWhateverWasSet()
        => driver.Run(s =>
        {
            var picture = new EnbNextScenePicture(s.Gl, s.Device) { Options = Large };
            foreach (var (state, value, back) in new (uint, uint, uint)[] { (0x7, 0, 1), (0xE, 0, 1), (0x17, 1, 4), (0x17, 5, 4), (0x16, 3, 1), (0x16, 2, 1), (0x2F, 12, 0), (0x34, 1, 0), (0x1B, 1, 0) })
            {
                var window = Frame(s, picture, () =>
                {
                    Cells(s);
                    s.State(state, value);
                }, () =>
                {
                    s.State(state, back);
                    s.Rect(0, 0, 320, s.Height, .5f, Red);
                });
                for (int i = 0; i < 48; i++)
                {
                    uint seen = window[i % 8 * 80 + 40, i / 8 * 80 + 40];
                    Assert.True(seen == (i % 8 < 4 && DepthOf(i) > .5f ? Red : Dark), $"state {state:X} = {value}, cell {i}: {seen:X8}");
                }
            }
            // A part of the depth's range, as the sky has it, and of the picture.
            var part = Frame(s, picture, () =>
            {
                Cells(s);
                s.Gl.DepthRange(.98f, 1f);
                s.Gl.Viewport(0, 0, 100, 80);
            }, () => s.Rect(0, 0, s.Width, s.Height, .5f, Red));
            for (int i = 0; i < 48; i++) Assert.True(part[i % 8 * 80 + 40, i / 8 * 80 + 40] == (DepthOf(i) > .5f ? Red : Dark), "cell " + i);
            picture.Release();
        });

    private static uint[] All1(Picture p)
    {
        var all = new uint[p.Width * p.Height];
        for (int y = 0; y < p.Height; y++) for (int x = 0; x < p.Width; x++) all[y * p.Width + x] = p[x, y];
        return all;
    }

    // A little of everything the programs have: colours with light above 1, a blend, the depth, half covered pixels.
    private static void World(EnbRealScene s)
    {
        s.Rect(10.3f, 10.6f, 60.2f, 50.7f, 0.5f, 0xFFC08040, 0xFF806040);
        s.Rect(40, 30, 90, 70, 0.6f, 0xFF20E0A0);
        s.State(0x1B, 1); s.State(0x14, 2);
        s.Rect(20, 20, 80, 40, 0.4f, 0xFF909090);
        s.State(0x1B, 0); s.State(0x14, 1);
    }

    [RealDriverFact]
    public void OffThePictureIsRetailsToTheLastBitAndNothingIsMade()
        => driver.Run(s =>
        {
            void Ui() => s.Rect(5, 5, 30, 30, 0.45f, Blue);
            uint[] retail = All1(Frame(s, null, () => World(s), Ui));
            Assert.Contains(retail, p => p != 0xFF000000);
            var picture = new EnbNextScenePicture(s.Gl, s.Device);
            Assert.Equal(EnbEnhancedGraphicsOptions.Default, picture.Options);
            foreach (var options in new[] { EnbEnhancedGraphicsOptions.Default, Off, Nothing })
            {
                picture.Options = options;
                int during = -1;
                Assert.Equal(retail, All1(Frame(s, picture, () => { during = s.Gl.DrawFramebuffer + s.Device.SceneAnisotropy; World(s); }, Ui)));
                Assert.Equal(0, during);
                Assert.False(picture.IsMade);
            }
            // On and off again: it is all gone, and the picture is retail's.
            picture.Options = All;
            Assert.NotEqual(retail, All1(Frame(s, picture, () => World(s), Ui)));
            Assert.True(picture.IsMade);
            picture.Options = Off;
            Assert.Equal(retail, All1(Frame(s, picture, () => World(s), Ui)));
            Assert.False(picture.IsMade);
        });

    [RealDriverFact]
    public void TheInterfaceIsDrawnOverItAsItIsAndKeepsTheDepthOfTheWorld()
        => driver.Run(s =>
        {
            var picture = new EnbNextScenePicture(s.Gl, s.Device);
            foreach (var options in new[] { Large, Bloom, Hdr, All, All })
            {
                picture.Options = options;
                var window = Frame(s, picture, () =>
                {
                    s.Rect(100, 100, 200, 200, 0.5f, Dark);
                    s.State(0x1B, 1); // the state of the world's last draw: blended, SRCALPHA and INVSRCALPHA
                    s.State(0x13, 5); s.State(0x14, 6);
                }, () =>
                {
                    s.Rect(300, 100, 340, 140, 0.5f, 0x80FFFFFF);      // half of white over black
                    s.State(0x1B, 0); s.State(0x13, 2); s.State(0x14, 1);
                    s.Rect(150, 150, 250, 180, 0.7f, Red);      // behind the world's rect, before nothing
                    s.Rect(110.5f, 110, 120.5f, 120, 0.2f, White);     // no glow, no softened edge
                });
                window.OnlyRect(300, 100, 340, 140, 0x00808080 | window[310, 110] & 0xFF000000, window[290, 110], $"{options}: blended");
                window.Is(Dark, 190, 195, $"{options}: the world where nothing of the interface is", 2);
                window.Is(Dark, 190, 165, $"{options}: the world before the interface", 2);
                window.Is(Red, 210, 165, $"{options}: the interface beside the world");
                window.OnlyRect(111, 110, 121, 120, White, Dark, $"{options}: a rect of the interface");
            }
            picture.Release();
        });

    [RealDriverFact]
    public void SupersamplingSoftensTheEdgesOfTheWorld()
        => driver.Run(s =>
        {
            var picture = new EnbNextScenePicture(s.Gl, s.Device) { Options = Large };
            // The left edge goes through the middle of a pixel (D3D8 has its centre on 10).
            void World1() => s.Rect(10f, 20, 60, 40, 0.5f, White);
            var plain = Frame(s, null, World1);
            Assert.All(new[] { plain[9, 30], plain[10, 30], plain[11, 30] }, p => Assert.True(p is White or 0xFF000000));
            var soft = Frame(s, picture, World1);
            uint[] edge = [soft[9, 30] & 0xFF, soft[10, 30] & 0xFF, soft[11, 30] & 0xFF];
            Assert.Contains(edge, p => p is > 0x30 and < 0xD0);
            soft.Is(White, 30, 30, "inside");
            soft.Is(0xFF000000, 5, 30, "outside");
            // Nothing moves: the same rect, but for its edge.
            for (int y = 24; y < 36; y++) for (int x = 0; x < 70; x++) if (x is < 9 or > 11 and < 59 or > 61) Assert.Equal(plain[x, y] & 0xFFFFFF, soft[x, y] & 0xFFFFFF);
            // Another frame in play does not make it anew, and a smaller window does.
            Assert.Equal(All1(soft), All1(Frame(s, picture, World1)));
            picture.Release();
        });

    [RealDriverFact]
    public void BloomIsLightAroundWhatIsBrightInTheWorldOnly()
        => driver.Run(s =>
        {
            var picture = new EnbNextScenePicture(s.Gl, s.Device) { Options = Bloom };
            var window = Frame(s, picture, () =>
            {
                s.Rect(100, 100, 140, 140, 0.5f, White);
                s.Rect(300, 100, 340, 140, 0.5f, Dark);
            }, () => s.Rect(200, 300, 240, 340, 0.5f, White));
            Assert.True((window[144, 120] & 0xFF) > 8, $"{window[144, 120]:X8}");
            window.Is(White, 120, 120, "the light itself");
            window.OnlyRect(300, 100, 340, 140, Dark, 0xFF000000, "what is dark");
            window.OnlyRect(200, 300, 240, 340, White, 0xFF000000, "the interface");
            // What the bloom needs goes with it, also when the picture is kept for something else.
            Assert.True(picture.HasBloom);
            picture.Options = Large;
            Frame(s, picture, () => { });
            Assert.True(picture.IsMade);
            Assert.False(picture.HasBloom);
            picture.Release();
        });

    /// <summary>"Bloom strength": half of it is less light round what is bright, and the light itself stays; at none of it nothing is made for it. With and without the tone mapping.</summary>
    [RealDriverFact]
    public void TheBloomIsAsStrongAsThePlayerWants()
        => driver.Run(s =>
        {
            foreach (bool hdr in new[] { false, true })
            {
                var picture = new EnbNextScenePicture(s.Gl, s.Device);
                uint At(int strength, out uint light)
                {
                    picture.Options = Bloom with { Hdr = hdr, BloomStrength = strength };
                    var window = Frame(s, picture, () => s.Rect(100, 100, 140, 140, 0.5f, White));
                    light = window[120, 120];
                    return window[144, 120] & 0xFF;
                }

                uint all = At(100, out uint full), half = At(50, out uint halved), little = At(5, out _), none = At(0, out uint plain);
                Assert.True(all > half && half > little && half > all / 4 && none == 0, $"{hdr}: {all} {half} {little} {none}");
                Assert.Equal((full, full), (halved, plain));
                Assert.False(picture.HasBloom && !hdr);
                Assert.Equal(all, At(100, out _));
                Assert.True(picture.HasBloom);
                picture.Release();
            }
        });

    /// <summary>Round a small bright light the glow only falls, whatever the height of the picture: no dots and no rings in it.</summary>
    [RealDriverTheory]
    [InlineData(640, 480)]
    [InlineData(1920, 1080)]
    [InlineData(2560, 1440)]
    [InlineData(3840, 2160)]
    public unsafe void TheGlowOfASmallLightFallsEvenly(int width, int height)
        => driver.Run(s =>
        {
            var gl = s.Gl;
            var target = new EnbNext.Rendering.OpenGL.EnbOpenGlScannerFramebuffer();
            var bloom = new EnbNext.Rendering.OpenGL.EnbOpenGlBloom();
            int picture = bloom.BeginScene(gl, target, 0, width, height, false, out _), x = width / 8 * 4, y = height / 8 * 4;
            gl.Viewport(0, 0, width, height);
            gl.ClearColor(0f, 0f, 0f, 1f);
            gl.Clear(0x4000);
            gl.Enable(0x0C11);
            gl.Scissor(x, y, 4, 4);
            gl.ClearColor(1f, 1f, 1f, 1f);
            gl.Clear(0x4000);
            gl.Disable(0x0C11);
            Assert.Null(bloom.CompleteScene(gl, picture, width, height, true));
            gl.BindFramebuffer(0x8D40, picture);
            var row = new byte[width * 4];
            fixed (byte* p = row) gl.ReadPixels(0, y + 2, width, 1, 0x1908, 0x1401, p);
            s.CheckErrors("the glow");
            var light = Enumerable.Range(0, 4 * 16 * height / 480).Select(i => row[(x + 2 + i) * 4]).ToArray();
            Assert.True(light[6] > 0, string.Join(' ', light));
            for (int i = 1; i < light.Length; i++) Assert.True(light[i] <= light[i - 1], $"at {i}: " + string.Join(' ', light));
            bloom.Reset(gl);
            target.Deinitialize(gl);
            gl.BindFramebuffer(0x8D40, 0);
        });

    private static byte[] Assemble(string text)
    {
        byte[] bytes = Encoding.ASCII.GetBytes(text);
        var shader = new EnbD3DXBufferSlot();
        var errors = new EnbD3DXBufferSlot();
        int hr = EnbD3DXAssemble.AssembleShader(EnbOpenGlSystemModules.Instance, bytes, bytes.Length, 0, null, shader, errors);
        Assert.True(hr == 0, errors.Value is { } e ? Encoding.Latin1.GetString(e.GetBufferPointer()!) : $"{hr:X8}");
        return shader.Value!.GetBufferPointer()!;
    }

    // The tone mapping of EnbOpenGlBloom: up to 0.75 a colour stays, above that it comes nearer and nearer to 1.
    private static uint Toned(float c)
    {
        float excess = MathF.Max(c - 0.75f, 0f);
        uint b = (uint)MathF.Round((MathF.Min(c, 0.75f) + excess / (1f + 4f * excess)) * 255f);
        return 0xFF000000 | b << 16 | b << 8 | b;
    }

    [RealDriverFact]
    public void WithHighRangeWhatIsBrighterThanWhiteIsToldApart()
        => driver.Run(s =>
        {
            var picture = new EnbNextScenePicture(s.Gl, s.Device);
            uint handle = s.Device.CreateVertexShader([0x20000000, 0x40020000, 0xFFFFFFFF], Assemble("vs.1.1\nmov oPos, v0\nmov oD0, c0\n"), 0);
            uint second = s.Device.CreateVertexShader([0x20000000, 0x40020000, 0xFFFFFFFF], Assemble("vs.1.1\nmov oPos, v0\nmov oD0, c1\nmov oD1, c0\n"), 0);
            void World1()
            {
                const uint nine = 0xFFE6E6E6; // 0.902
                // 0: as it is; 1: added in the picture; 2: a stage's MODULATE2X; 3: the specular sum; 4: the light of the vertices; 5: a vertex shader's colour; 6 to 8: MODULATE4X, ADD, ADDSIGNED; 9: the specular light; 10: a vertex shader's specular colour
                s.Rect(10, 10, 30, 30, 0.5f, 0xFF999999);
                s.Rect(50, 10, 70, 30, 0.5f, nine);
                s.State(0x1B, 1); s.State(0x14, 2);
                s.Rect(50, 10, 70, 30, 0.5f, nine);
                s.State(0x1B, 0); s.State(0x14, 1);
                s.State(0x3C, nine);
                s.Stage(0, 5, 0, 3, 2, 0, 0);
                s.Rect(90, 10, 110, 30, 0.5f, nine);
                s.Stage(0, 2, 0, 0, 2, 0, 0);
                s.State(0x1D, 1);
                s.Rect(130, 10, 150, 30, 0.5f, nine, 0x00999999);
                s.State(0x1D, 0);
                s.State(0x89, 1); s.State(0x8D, 0); s.State(0x8B, 0xFFFFFFFF);
                s.Device.SetMaterial(new EnbDX8Material { Ambient = Vector4.One, Emissive = new(0.5f, 0.5f, 0.5f, 0f), Diffuse = Vector4.One });
                s.Rect(170, 10, 190, 30, 0.5f, White);
                s.State(0x89, 0);
                s.Device.SetVertexShaderConstant(0, [new Vector4(1.5f, 1.5f, 1.5f, 1f)]);
                s.Device.SetVertexShader(handle);
                void Shaded(float x) => s.DrawBytes(EnbRealScene.Pack(EnbRealScene.Xyz, [s.At(x, 10, 0.5f), s.At(x + 20, 10, 0.5f), s.At(x, 30, 0.5f), s.At(x + 20, 30, 0.5f)]), 4, [0, 1, 2, 2, 1, 3], 4, 2);
                Shaded(210);
                s.State(0x1D, 1);
                s.Device.SetVertexShaderConstant(1, [new Vector4(0f, 0f, 0f, 1f)]);
                s.Device.SetVertexShader(second);
                Shaded(410);
                s.State(0x1D, 0);
                foreach (uint op in new uint[] { 6, 7, 8 })
                {
                    s.Stage(0, op, 0, 3, 2, 0, 0);
                    s.Rect(10 + 40 * op, 10, 30 + 40 * op, 30, 0.5f, nine);
                }
                s.Stage(0, 2, 0, 0, 2, 0, 0);
                s.State(0x89, 1); s.State(0x8B, 0u); s.State(0x1D, 1); s.State(0x8E, 0);
                s.Device.SetMaterial(new EnbDX8Material { Diffuse = new(0f, 0f, 0f, 1f), Specular = Vector4.One, Power = 1f });
                s.Device.SetLight(0, new EnbDX8Light { Type = 3, Direction = Vector3.UnitZ, Specular = new(1.5f, 1.5f, 1.5f, 0f) });
                s.Device.LightEnable(0, true);
                var facing = -Vector3.UnitZ;
                s.Quad(EnbRealScene.Plain | EnbRealScene.Normal, s.At(370, 10, 0.5f) with { Normal = facing }, s.At(390, 10, 0.5f) with { Normal = facing }, s.At(370, 30, 0.5f) with { Normal = facing }, s.At(390, 30, 0.5f) with { Normal = facing });
                s.Device.LightEnable(0, false);
                s.State(0x89, 0); s.State(0x1D, 0);
            }
            float n = 0xE6 / 255f;
            float[] light = [0.6f, n + n, 2f * n * n, n + 0.6f, 1.5f, 1.5f, 4f * n * n, n + n, n + n - 0.5f, 1.5f, 1.5f];
            var plain = Frame(s, null, World1);
            picture.Options = Hdr;
            var high = Frame(s, picture, World1);
            for (int i = 0; i < light.Length; i++)
            {
                plain.Is(Picture.Pack(new Vector4(light[i], light[i], light[i], 1f)), 20 + 40 * i, 20, "D3D8, " + i, 2);
                high.Is(Toned(light[i]), 20 + 40 * i, 20, "high range, " + i, 2);
            }
            // The interface keeps D3D8's limit.
            var over = Frame(s, picture, () => { }, World1);
            for (int i = 2; i < light.Length; i++) over.Is(White, 20 + 40 * i, 20, "the interface, " + i);
            var half = Frame(s, picture, () => { }, () =>
            {
                World1();
                s.State(0x1B, 1); s.State(0x13, 5); s.State(0x14, 6);
                s.Rect(0, 0, 500, 40, 0.4f, 0x80000000); // half of what is there
                s.State(0x1B, 0); s.State(0x13, 2); s.State(0x14, 1);
            });
            for (int i = 2; i < light.Length; i++) Assert.InRange(half[20 + 40 * i, 20] & 0xFF, 0x7Eu, 0x80u);
            s.Device.DeleteVertexShader(handle);
            s.Device.DeleteVertexShader(second);
            picture.Release();
        });

    [RealDriverFact]
    public void ALimitThatD3D8HasBeforeTheLastStepIsThereWithoutHighRangeAndAlphaHasItAlways()
        => driver.Run(s =>
        {
            uint handle = s.Device.CreateVertexShader([0x20000000, 0x40020000, 0xFFFFFFFF], Assemble("vs.1.1\nmov oPos, v0\nmov oD0, c0\n"), 0);
            void World1()
            {
                // 1.5 out of the vertices, then half of it.
                s.State(0x3C, 0xFF808080);
                s.Stage(0, 4, 0, 3, 2, 0, 0);
                s.Device.SetVertexShaderConstant(0, [new Vector4(1.5f, 1.5f, 1.5f, 1f)]);
                s.Device.SetVertexShader(handle);
                s.DrawBytes(EnbRealScene.Pack(EnbRealScene.Xyz, [s.At(10, 10, 0.5f), s.At(30, 10, 0.5f), s.At(10, 30, 0.5f), s.At(30, 30, 0.5f)]), 4, [0, 1, 2, 2, 1, 3], 4, 2);
                // An alpha of 0.9 + 0.9, by which the colour is multiplied.
                s.State(0x3C, 0xE6000000);
                s.Stage(0, 2, 0, 0, 7, 0, 3);
                s.State(0x1B, 1); s.State(0x13, 5); s.State(0x14, 1);
                s.Rect(50, 10, 70, 30, 0.5f, 0xE6666666);
                s.State(0x1B, 0); s.State(0x13, 2); s.State(0x14, 1);
                s.Stage(0, 2, 0, 0, 2, 0, 0);
            }
            var plain = Frame(s, null, World1);
            Assert.InRange(plain[20, 20] & 0xFF, 0x7Fu, 0x81u);
            Assert.InRange(plain[60, 20] & 0xFF, 0x65u, 0x67u);
            var picture = new EnbNextScenePicture(s.Gl, s.Device) { Options = Hdr };
            var high = Frame(s, picture, World1);
            Assert.InRange(high[20, 20] & 0xFF, 0xBFu, 0xC1u);
            Assert.InRange(high[60, 20] & 0xFF, 0x65u, 0x67u);
            s.Device.DeleteVertexShader(handle);
            picture.Release();
        });

    [RealDriverFact]
    public void AnisotropicFilteringSharpensTheTexturesOfTheWorld()
        => driver.Run(s =>
        {
            // Every level has a colour of its own: 0 red, 1 green, then blue.
            var levels = new byte[7][];
            for (int l = 0; l < 7; l++) levels[l] = EnbRealScene.Words([.. Enumerable.Repeat(l == 0 ? Red : l == 1 ? Green : Blue, (64 >> l) * (64 >> l))]);
            var texture = s.Texture(64, 64, EnbOpenGlDX8Texture.A8R8G8B8, levels);
            var single = s.Texture(64, 64, EnbOpenGlDX8Texture.A8R8G8B8, EnbRealScene.Words([.. Enumerable.Range(0, 64 * 64).Select(i => 0xFF000000 | (uint)(i * 2654435761L >> 7 & 0xFFFFFF))]));
            // 64 texels over 64 pixels to the right, over 8 down: as a floor seen from the side.
            void Floor(float y) => s.Rect(100, y, 164, y + 8, 0.5f);
            void Filters(uint min, uint mip) { s.Device.SetTextureStageState(0, 16, 2); s.Device.SetTextureStageState(0, 17, min); s.Device.SetTextureStageState(0, 18, mip); }
            void World1()
            {
                s.ShowTexture(texture);
                Filters(2, 1); Floor(10);
                Filters(2, 2); Floor(30);
                s.State(0x1B, 1); Floor(50); s.State(0x1B, 0);
                Filters(1, 1); Floor(70);
                Filters(2, 0); Floor(90);
                s.Rect(300, 10, 308, 18, 0.5f); // smaller both ways
                Filters(2, 1); s.Rect(340, 10, 362, 32, 0.5f); // between two levels, of which only one is taken
                s.ShowTexture(single);
                Filters(2, 1); Floor(110);
                s.Stage(0, 2, 0, 0, 2, 0, 0);
            }
            var plain = Frame(s, null, World1);
            uint[] plainInterface = All1(Frame(s, null, () => { }, World1));
            var picture = new EnbNextScenePicture(s.Gl, s.Device) { Options = Sharp };
            var sharp = Frame(s, picture, World1);
            foreach (int y in new[] { 14, 34 })
            {
                plain.Is(Blue, 130, y, "plain, " + y);
                sharp.Is(Red, 130, y, "sharp, " + y, 40);
            }
            // Blended, not smoothed, or without the smaller levels: as before.
            foreach (int y in new[] { 54, 74, 94 }) Assert.Equal(plain[130, y], sharp[130, y]);
            sharp.Is(Red, 304, 14, "no smaller levels");
            Assert.Contains(plain[350, 20], new[] { Green, Blue });
            Assert.True((sharp[350, 20] >> 8 & 0xFF) > 0x20 && (sharp[350, 20] & 0xFF) > 0x20, $"{sharp[350, 20]:X8}");
            for (int x = 100; x < 164; x++) Assert.Equal(plain[x, 114], sharp[x, 114]);
            Assert.False(picture.IsMade);
            // The interface too.
            Assert.Equal(plainInterface, All1(Frame(s, picture, () => { }, World1)));
        });

    [RealDriverFact]
    public void AFrameThatBrokeOffAndAnotherSizeAreNoHindrance()
        => driver.Run(s =>
        {
            var picture = new EnbNextScenePicture(s.Gl, s.Device) { Options = All };
            uint[] whole = All1(Frame(s, picture, () => World(s)));
            picture.Begin();
            s.Rect(0, 0, 50, 50, 0.5f, Red);
            // No SceneDrawn and no End: the next frame begins.
            Assert.Equal(whole, All1(Frame(s, picture, () => World(s))));
            Assert.Equal(0, s.Gl.DrawFramebuffer);
            picture.Begin();
            picture.End();
            picture.End();
            Assert.Equal(0, s.Gl.DrawFramebuffer);
            // The device gets another size, the pictures too.
            s.Device.Reset(new EnbDX8PresentParameters { BackBufferWidth = 200, BackBufferHeight = 150 });
            s.Device.SetViewport(new EnbDX8Viewport { Width = 200, Height = 150, MaxZ = 1f });
            s.Target = (200, 150);
            picture.Options = Large;
            picture.Begin();
            Assert.Equal((200, 150), picture.Size);
            Assert.Equal(2, s.Gl.DrawScale);
            s.Device.Clear(7, 0xFF000000, 1f, 0);
            s.Rect(-0.5f, -0.5f, 199.5f, 149.5f, 0.5f, Green); // the whole of it: D3D8 has the pixel centres on whole coordinates
            picture.End();
            Assert.Equal(1, s.Gl.DrawScale);
            var window = s.Window();
            window.Is(Green, 199, window.Height - 1, "the last pixel to the right");
            window.Is(Green, 0, window.Height - 150, "the first row");
            picture.Release();
        });

    [RealDriverFact]
    public void WhatTheDeviceHadSetStaysSet()
        => driver.Run(s =>
        {
            var picture = new EnbNextScenePicture(s.Gl, s.Device);
            int array = s.Gl.GenVertexArray();
            s.Gl.BindVertexArray(array);
            foreach (var options in new[] { Large, Bloom, Hdr, All })
            {
                picture.Options = options;
                Frame(s, picture, () => s.Rect(-0.5f, -0.5f, s.Width, s.Height, 0.5f, White));
                // No depth is written and only red, since the frame before; and the frame clears no colours, as a planet's: what nobody draws over is black.
                s.State(0xE, 0); s.State(0xA8, 1);
                picture.Begin();
                s.Device.Clear(2, 0, 1f, 0);
                s.Rect(100, 100, 140, 140, 0.3f, Dark);
                s.Rect(100, 100, 140, 140, 0.6f, 0xFF606060);
                picture.SceneDrawn();
                s.Gl.GetIntegerv(0x85B5, out int now);
                Assert.Equal(array, now);
                s.Rect(200, 100, 240, 140, 0.3f, 0xFF000000);
                s.Rect(200, 100, 240, 140, 0.6f, White);
                picture.End();
                var window = s.Window();
                window.Is(0x00600000, 120, 120, $"{options}: the world", 3);
                window.Is(0x00FF0000, 220, 120, $"{options}: the interface");
                Assert.Equal(0u, window[400, 300] & 0xFFFFFF);
                s.State(0xE, 1); s.State(0xA8, 0xF);
            }
            // The world's last draw wrote only red: the glow has all its colours.
            picture.Options = Bloom;
            var glow = Frame(s, picture, () => { s.Rect(100, 100, 140, 140, 0.5f, White); s.State(0xA8, 1); }, () => s.State(0xA8, 0xF));
            Assert.True((glow[144, 120] >> 8 & 0xFF) > 8, $"{glow[144, 120]:X8}");
            picture.Release();
            s.Gl.BindVertexArray(0);
            s.Gl.DeleteVertexArray(array);
        });

    // What the driver does not have: the picture itself, what the bloom needs, and the limits the large one asks for.
    [RealDriverTheory]
    [InlineData("glRenderbufferStorage", true)]
    [InlineData("glUniform2f", true)]
    [InlineData("glUniform2f", false)]
    [InlineData("glGetIntegerv", true)]
    [InlineData("glTexParameteri", true)]
    [InlineData("glBlitFramebuffer", true)]
    public void WhatFailsIsOffUntilTheEndAndToldOnce(string missing, bool bloom)
        => driver.Run(s =>
        {
            void Ui() => s.Rect(5, 5, 30, 30, 0.45f, Blue);
            uint[] plain = All1(Frame(s, null, () => World(s), Ui));
            int asked = 0;
            bool gone = false; // it makes itself with some of them
            var gl = new EnbNext.Rendering.OpenGL.EnbGlApi(s.Gl.ContextInfo.Version, name =>
            {
                asked++;
                return gone && name == missing ? 0 : s.Gl.GetProcAddress(name);
            });
            var told = new List<string>();
            var picture = new EnbNextScenePicture(gl, s.Device) { Options = missing is "glGetIntegerv" or "glTexParameteri" ? Large : bloom ? Bloom : Hdr, Told = told.Add };
            gone = true;
            for (int frame = 0; frame < 4; frame++)
            {
                if (frame == 2) picture.Options = Off;
                if (frame == 3) picture.Options = All;
                if (frame == 1) asked = 0;
                picture.Begin();
                s.Device.Clear(7, 0xFF000000, 1f, 0);
                World(s);
                picture.SceneDrawn();
                Ui();
                picture.End();
                s.CheckErrors("the frame");
                Assert.Equal(0, gl.DrawFramebuffer);
                Assert.False(picture.IsMade);
                Assert.StartsWith("Better graphics are off: ", Assert.Single(told), StringComparison.Ordinal);
                Assert.Equal(told[0], picture.Failure);
                if (frame > 0) Assert.Equal((0, 0), (asked, s.Device.SceneAnisotropy));
                // The frame in which it failed has what was drawn, too; light above white may be cut off in it.
                if (frame > 0 || bloom) Assert.Equal(plain, All1(s.Window()));
                else Assert.Contains(s.Window()[10, 10], new[] { Blue });
            }
        });

    [RealDriverFact]
    public void AFrameMakesNothing()
        => driver.Run(s =>
        {
            var picture = new EnbNextScenePicture(s.Gl, s.Device);
            foreach (var options in new[] { Off, Sharp, Large, Bloom, Hdr, All })
            {
                picture.Options = options;
                for (int i = 0; i < 3; i++) { picture.Begin(); picture.SceneDrawn(); picture.End(); }
                long before = GC.GetAllocatedBytesForCurrentThread();
                for (int i = 0; i < 20; i++) { picture.Begin(); picture.SceneDrawn(); picture.End(); }
                Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
            }
            picture.Release();
        });
}
