using System.Numerics;
using System.Runtime.InteropServices;
using EnbNext.Host.Sdl;
using EnbNext.Rendering.OpenGL;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The graphics device goes away, or the player takes another card, and nothing of the ported client ends. Here what the device answers, and that no name of the old context is
/// used on the new one.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbHostDeviceTests
{
    private const int DeviceLost = unchecked((int)0x88760868), DeviceNotReset = unchecked((int)0x88760869);

    [Fact]
    public void ALostDeviceSaysSoUntilItsReset()
        => EnbOpenGlDX8DeviceTests.WithDeviceAndGl((device, gl) =>
        {
            Assert.Equal((0, 0), (device.Present(), device.TestCooperativeLevel()));
            bool lost = true;
            device.Lost = () => lost;
            Assert.Equal((DeviceLost, DeviceLost), (device.Present(), device.TestCooperativeLevel()));
            lost = false;
            device.Renew(gl);
            Assert.Equal((DeviceLost, DeviceNotReset), (device.Present(), device.TestCooperativeLevel()));
            Assert.Equal(0, device.Reset(new EnbDX8PresentParameters { BackBufferWidth = 640, BackBufferHeight = 480 }));
            Assert.Equal((0, 0), (device.Present(), device.TestCooperativeLevel()));
        });

    [Fact]
    public void BetweenTheContextsNoNameIsDeletedBoundOrWritten()
        => EnbOpenGlDX8DeviceTests.WithDeviceAndGl((device, gl) =>
        {
            Assert.Equal(0, device.CreateTexture(4, 4, 1, 0, EnbOpenGlDX8Texture.A8R8G8B8, 1, out var kept));
            Assert.Equal(0, device.CreateTexture(4, 4, 1, 0, EnbOpenGlDX8Texture.A8R8G8B8, 1, out var released));
            Assert.Equal(0, device.CreateTexture(4, 4, 1, EnbOpenGlDX8Texture.UsageRenderTarget, EnbOpenGlDX8Texture.A8R8G8B8, 0, out var target));
            Assert.Equal(0, device.CreateVertexBuffer(16, 0, 0, 1, out var buffer));
            Assert.Equal(0, device.CreateIndexBuffer(16, 0, 101, 1, out var indices));
            Assert.Equal(0, device.CreateCubeTexture(4, 1, 0, EnbOpenGlDX8Texture.A8R8G8B8, 1, out var cube));
            Assert.Equal(0, device.CreateCubeTexture(4, 1, 0, EnbOpenGlDX8Texture.A8R8G8B8, 1, out var releasedCube));
            Assert.Equal(0, cube!.GetCubeMapSurface(2, 0, out var face));
            Assert.Equal(7, device.GlObjects);
            device.Renew(gl);
            EnbOpenGlDX8DeviceTests.Calls.Clear();
            released!.Release();
            target!.Release();
            indices!.Release();
            releasedCube!.Release();
            kept!.UnlockRect(0);
            face!.UnlockRect();
            Assert.Equal(0, buffer!.Lock(0, 0, out _, 0));
            buffer.Unlock();
            device.CreateTexture(4, 4, 1, 0, EnbOpenGlDX8Texture.A8R8G8B8, 1, out var made);
            device.SetVertexShader(0x142);
            Assert.Empty(EnbOpenGlDX8DeviceTests.Calls);
            Assert.Equal(4, device.GlObjects);
            device.Reset(default);
            face.Release();
            cube.Release();
            Assert.NotEqual(0, ((EnbOpenGlDX8Texture)made!).Name);
            Assert.NotEmpty(EnbOpenGlDX8DeviceTests.Calls);
            kept.Release();
            made.Release();
            buffer.Release();
            Assert.Equal(0, device.GlObjects);
        });

    [Fact]
    public void AVertexShaderIsMadeAgainAndTheCurrentOneIsCurrent()
        => EnbOpenGlDX8DeviceTests.WithDeviceAndGl((_, gl) =>
        {
            var device = new EnbOpenGlDX8Device(gl, 10, 11, 12, stagesLocation: 13, fixedProgram: 99);
            var calls = EnbOpenGlDX8DeviceTests.Calls;
            uint[] declaration = [0x20000000, 0x40030000, 0xFFFFFFFF];
            byte[] function = MemoryMarshal.AsBytes<uint>([0xFFFE0101, 0x01, 0xC00F0000, 0x90E40000, 0xFFFF]).ToArray(); // mov oPos, v0
            uint kept = Make(), gone = Make();
            uint Make()
            {
                Assert.Equal(0, device.CreateVertexShader(declaration, function, out uint handle, 0));
                return handle;
            }
            device.SetVertexShader(gone);
            device.Renew(gl);
            calls.Clear();
            device.DeleteVertexShader(gone);
            uint made = Make();
            device.SetVertexShader(kept);
            device.SetVertexShader(0x142);
            device.SetVertexShader(kept);
            Assert.Empty(calls);
            device.Reset(default);
            Assert.Equal(2, calls.Count(c => c.EndsWith(" 0 v0", StringComparison.Ordinal)));
            Assert.NotEqual(0, device.VertexShaderProgram(made)!.Program);
            Assert.Equal($"UseProgram {device.VertexShaderProgram(kept)!.Program}", calls.Last(c => c.StartsWith("UseProgram", StringComparison.Ordinal)));
            device.SetVertexShader(0x142);
            calls.Clear();
            device.Renew(gl);
            device.Reset(default);
            Assert.Equal("UseProgram 99", calls.Last(c => c.StartsWith("UseProgram", StringComparison.Ordinal)));
        });

    [Fact]
    public void TheHostsNewFramebufferIsTheBackBufferAndEachStateIsSentAgain()
        => EnbOpenGlDX8DeviceTests.WithDeviceAndGl((device, gl) =>
        {
            const int framebuffer = 0x8D40;
            var calls = EnbOpenGlDX8DeviceTests.Calls;
            Assert.Equal(0, device.CreateTexture(4, 4, 1, EnbOpenGlDX8Texture.UsageRenderTarget, EnbOpenGlDX8Texture.A8R8G8B8, 0, out var target));
            gl.BindFramebuffer(framebuffer, 5); // the host's on the old context
            device.SetRenderTarget(target!.GetSurfaceLevel(0), null);
            device.SetRenderState(0x1A, 0);
            device.SetRenderState(0x1B, 1);
            gl.BindFramebuffer(framebuffer, 7); // and on the new one
            device.Renew(gl);
            calls.Clear();
            device.Reset(new EnbDX8PresentParameters { BackBufferWidth = 640, BackBufferHeight = 480 });
            Assert.Equal(7, gl.DrawFramebuffer);
            Assert.Same(device.GetBackBuffer(0, 0), device.GetRenderTarget());
            Assert.Contains(calls, c => c.StartsWith("Enable", StringComparison.Ordinal) && c.EndsWith((0x0BE2).ToString(), StringComparison.Ordinal)
                || c.StartsWith("Enable", StringComparison.Ordinal) && c.EndsWith("BE2", StringComparison.OrdinalIgnoreCase));
            Assert.Contains(calls, c => c.StartsWith("Disable", StringComparison.Ordinal) && (c.EndsWith((0x0BD0).ToString(), StringComparison.Ordinal) || c.EndsWith("BD0", StringComparison.OrdinalIgnoreCase)));
            gl.BindFramebuffer(framebuffer, 0);
        });

    [Fact]
    public void WhatNobodyReleasedLeavesNoPlace()
        => EnbOpenGlDX8DeviceTests.WithDeviceAndGl((device, _) =>
        {
            var on = (EnbOpenGlObjects)typeof(EnbOpenGlDX8Device).GetField("_on", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(device)!;
            var places = (System.Collections.ICollection)typeof(EnbOpenGlObjects).GetField("_objects", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(on)!;
            [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
            void Lose(int count) { for (int i = 0; i < count; i++) device.CreateVertexBuffer(4, 0, 0, 1, out IEnbDX8VertexBuffer? lost); }
            for (int round = 0; round < 8; round++)
            {
                Lose(200);
                GC.Collect();
                GC.WaitForPendingFinalizers();
                GC.Collect();
            }
            Assert.InRange(places.Count, 0, 600); // of 1600
        });

    [Fact]
    public void AResetForAnotherSizeMakesNothingAgain()
        => EnbOpenGlDX8DeviceTests.WithDeviceAndGl((device, _) =>
        {
            device.CreateTexture(4, 4, 1, 0, EnbOpenGlDX8Texture.A8R8G8B8, 1, out var texture);
            EnbOpenGlDX8DeviceTests.Calls.Clear();
            device.Reset(new EnbDX8PresentParameters { BackBufferWidth = 800, BackBufferHeight = 600 });
            Assert.Empty(EnbOpenGlDX8DeviceTests.Calls);
            texture!.Release();
        });

    [Fact]
    public void WithoutAHostThereIsNothingToRenew()
    {
        Assert.Null(EnbRetailHost.Current);
        Assert.False(EnbRetailHost.Renew(new EnbGlApi(new(EnbGlProfileType.OpenGLES, 3, 0), EnbOpenGlDX8NoAllocationTests.Resolve)));
        EnbRetailHost.AskWhetherLost(() => true);
    }
}

/// <summary>The same on the graphics card. The device is not taken away by force (that would reset the card for every program): the window gets a new one, as after a loss.</summary>
[Trait("Category", "RealDriver")]
[Collection(EnbRealDriverCollection.Name)]
public sealed unsafe class EnbHostDeviceRealDriverTests(EnbRealDriver driver)
{
    // A name of each kind that the old context never had: whoever makes one now takes the first numbers of the new context.
    private static void TakeNames(EnbGlApi gl)
    {
        for (int i = 0; i < 40; i++)
        {
            gl.BindTexture(0x0DE1, gl.GenTexture());
            gl.BindBuffer(EnbGlConstants.GL_ARRAY_BUFFER, gl.GenBuffer());
        }
        gl.BindTexture(0x0DE1, 0);
        gl.BindBuffer(EnbGlConstants.GL_ARRAY_BUFFER, 0);
    }

    private static uint[] Pixels(SdlGameWindow window)
    {
        var pixels = new uint[window.PixelWidth * window.PixelHeight];
        fixed (uint* p = pixels) window.Gl.ReadPixels(0, 0, window.PixelWidth, window.PixelHeight, 0x1908, 0x1401, (byte*)p);
        Assert.Equal(0, window.Gl.GetError());
        return pixels;
    }

    [RealDriverFact]
    public void TexturesBuffersStatesAndTargetsAreThereAgain()
        => driver.OnWindow(window =>
        {
            long luid = window.AdapterLuid!.Value;
            var s = new EnbRealScene(window, EnbOpenGlDX8Program.Create(window.Gl));
            var random = new Random(4);
            var made = new List<IEnbDX8BaseTexture>();
            foreach (var (format, sizes) in new (uint, int[])[] { (EnbOpenGlDX8Texture.A8R8G8B8, [256, 64, 16]), (EnbOpenGlDX8Texture.A1R5G5B5, [128]), (EnbOpenGlDX8Texture.A4R4G4B4, [128]),
                (EnbOpenGlDX8Texture.R5G6B5, [128]), (EnbOpenGlDX8Texture.A8, [64]), (EnbOpenGlDX8Texture.Dxt1, [32]), (EnbOpenGlDX8Texture.Dxt5, [64]), (EnbOpenGlDX8Texture.Dxt3, [64, 16, 16, 16]) })
            {
                var levels = sizes.Select(n => { var bytes = new byte[n]; random.NextBytes(bytes); return bytes; }).ToArray();
                made.Add(s.Texture(8, 8, format, levels));
            }
            Assert.Equal(0, s.Device.CreateCubeTexture(4, 1, 0, EnbOpenGlDX8Texture.A8R8G8B8, 1, out var cube));
            for (uint face = 0; face < 6; face++)
            {
                Assert.Equal(0, cube!.GetCubeMapSurface(face, 0, out var surface));
                random.NextBytes(surface!.LockRect(null, 0, out _).Span);
                surface.UnlockRect();
                surface.Release();
            }
            Assert.Equal(0, s.Device.CreateTexture(32, 32, 1, 1, EnbOpenGlDX8Texture.A8R8G8B8, 0, out var target));
            // A rect whose vertices and indices stay in buffers of the managed pool.
            Assert.Equal(0, s.Device.CreateVertexBuffer(4 * 28, 0, 0, 1, out var vertices));
            Assert.Equal(0, vertices!.Lock(0, 0, out var bits, 0));
            EnbRealScene.Pack(EnbRealScene.Plain, [s.At(300, 300, 0.4f, 0xFF3366CC), s.At(360, 300, 0.4f, 0xFFCC3366), s.At(300, 340, 0.4f, 0xFF66CC33), s.At(360, 340, 0.4f, 0xFFFFFFFF)]).CopyTo(bits);
            vertices.Unlock();
            Assert.Equal(0, s.Device.CreateIndexBuffer(12, 0, 101, 1, out var indices));
            Assert.Equal(0, indices!.Lock(0, 0, out bits, 0));
            MemoryMarshal.AsBytes<ushort>([0, 1, 2, 2, 1, 3]).CopyTo(bits);
            indices.Unlock();

            var depth = s.Device.GetDepthStencilSurface()!;
            uint[] Frame()
            {
                s.Device.Clear(7, 0xFF102030, 1f, 0);
                for (int i = 0; i < made.Count; i++)
                {
                    s.ShowTexture(made[i]);
                    s.Rect(10 + i * 80, 10, 74 + i * 80, 74, 0.5f);
                    s.Rect(10 + i * 80, 90, 14 + i * 80, 94, 0.5f); // small: the lower levels, where there are some
                }
                s.Device.SetTexture(0, cube);
                s.Device.SetTextureStageState(0, 24, 0);
                s.Rect(10, 200, 74, 264, 0.5f);
                s.Device.SetTexture(0, null);
                s.Stage(0, 2, 0, 0, 2, 0, 0);
                var level = target!.GetSurfaceLevel(0);
                s.Device.SetRenderTarget(level, null);
                level.Release();
                s.Target = (32, 32);
                s.Device.Clear(1, 0xFF00FF80, 1f, 0);
                s.Rect(4, 4, 20, 12, 0.5f, 0xFFFF0040);
                s.BindWindow();
                s.Device.SetRenderTarget(s.Device.GetBackBuffer(0, 0)!, depth);
                s.ShowTexture(target);
                s.Rect(200, 200, 264, 264, 0.5f);
                s.Device.SetTexture(0, null);
                s.Stage(0, 2, 0, 0, 2, 0, 0);
                s.Device.SetVertexShader(EnbRealScene.Plain);
                s.Device.SetStreamSource(0, vertices, 28);
                s.Device.SetIndices(indices, 0);
                s.Device.DrawIndexedPrimitive(4, 0, 4, 0, 2);
                s.Rect(300, 320, 400, 400, 0.6f, 0xFF808080); // behind it, by the depth states
                return Pixels(window);
            }

            // States that are not GL's own at its start.
            s.State(0x16, 1);
            s.State(0xF, 1);
            s.State(0x18, 8);
            s.State(0x19, 5);
            var first = Frame();
            Assert.True(first.Distinct().Count() > 100);
            Assert.Equal(first, Frame());
            for (int round = 0; round < 2; round++)
            {
                window.RemakeDevice(luid);
                TakeNames(window.Gl);
                s.Device.Renew(window.Gl);
                Assert.Equal(0, s.Device.Reset(new EnbDX8PresentParameters { BackBufferWidth = (uint)s.Width, BackBufferHeight = (uint)s.Height }));
                Assert.Equal(0, window.Gl.GetError());
                Assert.Equal(first, Frame());
            }
            foreach (var texture in made) texture.Release();
            cube!.Release();
            target!.Release();
            s.Device.SetStreamSource(0, null, 0);
            s.Device.SetIndices(null, 0);
            vertices.Release();
            indices.Release();
            Assert.Equal(0, s.Device.GlObjects);
            Assert.Equal(0, window.Gl.GetError());
        });

    [RealDriverFact]
    public void ATargetHasItsDepthAgain()
        => driver.OnWindow(window =>
        {
            long luid = window.AdapterLuid!.Value;
            var s = new EnbRealScene(window, EnbOpenGlDX8Program.Create(window.Gl));
            Assert.Equal(0, s.Device.CreateTexture(32, 32, 1, 1, EnbOpenGlDX8Texture.A8R8G8B8, 0, out var color));
            Assert.Equal(0, s.Device.CreateTexture(32, 32, 1, 2, 0x4B, 0, out var depth));
            for (int round = 0; round < 2; round++)
            {
                s.Device.SetRenderTarget(color!.GetSurfaceLevel(0), depth!.GetSurfaceLevel(0));
                s.Target = (32, 32);
                Assert.Equal(0x8CD5, window.Gl.CheckFramebufferStatus(0x8D40));
                s.Device.Clear(7, 0xFF000000, 1f, 0);
                s.Rect(0, 0, 32, 32, 0.2f, 0xFF00FF00);
                s.Rect(0, 0, 32, 32, 0.8f, 0xFFFF0000); // behind it
                uint pixel;
                window.Gl.ReadPixels(16, 16, 1, 1, 0x1908, 0x1401, (byte*)&pixel);
                Assert.Equal(0xFF00FF00, pixel);
                Assert.Equal(0, window.Gl.GetError());
                // Lost while the target is bound: the back buffer is bound behind the Reset.
                window.RemakeDevice(luid);
                s.Device.Renew(window.Gl);
                s.Device.Reset(new EnbDX8PresentParameters { BackBufferWidth = (uint)s.Width, BackBufferHeight = (uint)s.Height });
                Assert.Equal(0, window.Gl.DrawFramebuffer);
                var bound = s.Device.GetRenderTarget();
                Assert.Same(s.Device.GetBackBuffer(0, 0), bound);
            }
        });

    [InstalledRealDriverFact]
    public void TheClientsObjectsAreDrawnOnTheNewDeviceAndNotWhileThereIsNone()
        => driver.OnWindow(window =>
        {
            long luid = window.AdapterLuid!.Value;
            var savedSleep = EnbDX8Wrapper.HostSleep;
            int slept = 0;
            EnbDX8Wrapper.HostSleep = _ => slept++;
            try
            {
                Assert.True(EnbRetailHost.Start(window.Gl, EnbOneRetailHostTests.Box, EnbOneRetailHostTests.ClientExecutable, null, window.PixelWidth, window.PixelHeight), EnbRetailHost.Diagnostic);
                var host = EnbRetailHost.Current!;
                bool lost = false;
                EnbRetailHost.AskWhetherLost(() => lost);
                var mesh = host.Create("BOX.BOX", "box.w3d", out string? diagnostic) ?? throw new InvalidOperationException(diagnostic);
                mesh.SetTransform(new EnbMatrix3D { M12 = 1, M23 = 1, M31 = 1, M34 = -3 });
                var scene = new EnbSimpleSceneClass { Ambient = new Vector3(0.7f, 0.5f, 0.3f) };
                scene.AddRenderObject(mesh);
                uint[] Frame()
                {
                    window.Gl.UseProgram(EnbRetailHost.Program);
                    Assert.Equal(0, EnbWW3D.BeginRender(true, true, new Vector3(0f, 0f, 1f), null));
                    EnbWW3D.RenderScene(scene, new EnbCameraClass(), false, false, Vector3.Zero);
                    EnbWW3D.EndRender(true);
                    return Pixels(window);
                }
                var first = Frame();
                Assert.True(first.Distinct().Count() > 1);
                for (int round = 0; round < 2; round++)
                {
                    lost = true;
                    slept = 0;
                    EnbWW3D.EndRender(true);
                    Assert.True(host.Dx8.DeviceLost);
                    Assert.Equal(1, slept);
                    Assert.NotEqual(0, EnbWW3D.RecoverDevice(host.Dx8)); // the scheduler draws nothing then (009179D0)
                    window.RemakeDevice(luid);
                    lost = false;
                    TakeNames(window.Gl);
                    window.Gl.UseProgram(0);
                    Assert.True(EnbRetailHost.Renew(window.Gl));
                    Assert.Equal(0, window.Gl.GetError());
                    window.Gl.GetIntegerv(0x8B8D, out int bound);
                    Assert.Equal(0, bound);
                    Assert.False(host.Dx8.DeviceLost);
                    Assert.Same(host, EnbRetailHost.Current);
                    Assert.Equal(first, Frame());
                    EnbRetailHost.Resize(400, 300);
                    EnbRetailHost.Resize(window.PixelWidth, window.PixelHeight);
                    Assert.Equal(first, Frame());
                }
                // The new one goes too while it is filled: said, and the next one is as good.
                lost = true;
                window.RemakeDevice(luid);
                Assert.False(EnbRetailHost.Renew(window.Gl));
                Assert.True(host.Dx8.DeviceLost);
                window.RemakeDevice(luid);
                lost = false;
                Assert.True(EnbRetailHost.Renew(window.Gl));
                Assert.Equal(first, Frame());
                scene.RemoveRenderObject(mesh);
            }
            finally
            {
                EnbRetailHost.Stop();
                EnbDX8Wrapper.HostSleep = savedSleep;
            }
        });
}
