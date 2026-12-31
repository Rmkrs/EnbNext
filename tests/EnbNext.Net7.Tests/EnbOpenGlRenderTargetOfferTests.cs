using System.Numerics;
using EnbNext.Assets;
using EnbNext.RetailRender;

namespace EnbNext.Net7.Tests;

/// <summary>The render-target formats CheckDeviceFormat offers, each with the storage of its own format.</summary>
[Collection(EnbSharedGlobalsCollection.Name)]
public sealed class EnbOpenGlRenderTargetOfferTests
{
    internal const uint A8R8G8B8 = 21, X8R8G8B8 = 22, R5G6B5 = 23, A1R5G5B5 = 25, A4R4G4B4 = 26;
    private const int InvalidCall = unchecked((int)0x8876086C);

    [Fact]
    public void Every_offered_format_can_be_made_and_no_other_one()
        => EnbOpenGlDX8DeviceTests.WithDeviceAndGl((device, gl) =>
        {
            var d3d = new EnbOpenGlD3D8(gl, device);
            uint[] offered = [A8R8G8B8, X8R8G8B8, R5G6B5, A1R5G5B5, A4R4G4B4];
            for (int f = 1; f < 25; f++)
            {
                uint format = EnbDX8Wrapper.ToD3DFormat(f);
                bool target = offered.Contains(format);
                Assert.Equal(target, d3d.CheckDeviceFormat(0, 1, 22, 1, 3, format));
                Assert.False(d3d.CheckDeviceFormat(0, 1, 22, 1, 5, format)); // no cube map as a target
                Assert.Equal(target ? 0 : InvalidCall, device.CreateTexture(8, 8, 1, 1, format, 0, out var texture));
                Assert.Equal(target, texture is not null);
            }
            Assert.Equal(InvalidCall, device.CreateTexture(8, 8, 1, 1, A8R8G8B8, 1, out _)); // a target lives in the default pool
        });

    [Theory]
    [InlineData(A8R8G8B8, "TexImage2D 0 8058 8 8 1908 1401")]
    [InlineData(X8R8G8B8, "TexImage2D 0 8051 8 8 1907 1401")]
    [InlineData(R5G6B5, "TexImage2D 0 8D62 8 8 1907 8363")]
    [InlineData(A1R5G5B5, "TexImage2D 0 8057 8 8 1908 8034")]
    [InlineData(A4R4G4B4, "TexImage2D 0 8056 8 8 1908 8033")]
    public void A_target_has_the_storage_of_its_format_and_cannot_be_locked(uint format, string storage)
        => EnbOpenGlDX8DeviceTests.WithDevice(device =>
        {
            var calls = EnbOpenGlDX8DeviceTests.Calls;
            calls.Clear();
            Assert.Equal(0, device.CreateTexture(8, 8, 1, 1, format, 0, out var texture));
            Assert.Contains(storage, calls);
            Assert.DoesNotContain(calls, c => c.StartsWith("TexParameteri", StringComparison.Ordinal) && c.Contains("8E4", StringComparison.Ordinal));
            calls.Clear();
            Assert.True(texture!.LockRect(0, out int pitch).IsEmpty);
            Assert.Equal(0, pitch);
            texture.UnlockRect(0);
            var surface = texture.GetSurfaceLevel(0);
            Assert.True(surface.LockRect(null, 0, out pitch).IsEmpty);
            Assert.True(surface.LockRect(new EnbD3DXRect(1, 1, 2, 2), 0, out pitch).IsEmpty);
            surface.UnlockRect();
            Assert.Empty(calls);
        });

    /// <summary>00498120 asks for R3G3B2, R5G6B5, A4R4G4B4 and X1R5G5B5 in that order.</summary>
    [InstalledRetailFact(windowsOnly: true)]
    public void The_shadow_target_is_R5G6B5()
        => EnbOpenGlDX8DeviceTests.WithDeviceAndGl((device, gl) =>
        {
            using var host = new EnbRetailStaticMeshes(EnbOneRetailHostTests.Box, device);
            host.CreateDevice(new EnbOpenGlD3D8(gl, device), 640, 480, EnbMissingTexture.Load(EnbOneRetailHostTests.ClientExecutable));
            Assert.Equal([2, 3, 4, 6, 7], Enumerable.Range(0, 25).Where(f => host.Dx8.Caps!.RenderTargetFormats[f]));
            var target = EnbShadowSource.CreateShadowRenderTarget(64, 64)!;
            Assert.Equal(R5G6B5, target.Surface!.GetLevelDesc(0).Format);
            target.ReleaseRef();
        });
}

/// <summary>The same on the graphics card, and the shadow of an object on the ground.</summary>
[Trait("Category", "RealDriver")]
[Collection(EnbRealDriverCollection.Name)]
public sealed class EnbOpenGlRenderTargetRealDriverTests(EnbRealDriver driver)
{
    // What D3D8 keeps of a colour drawn into the format, to the nearest step or the one below it, and what a stage reads.
    [RealDriverTheory]
    [InlineData(EnbOpenGlRenderTargetOfferTests.A8R8G8B8, 8, 8, 8, 8)]
    [InlineData(EnbOpenGlRenderTargetOfferTests.X8R8G8B8, 0, 8, 8, 8)]
    [InlineData(EnbOpenGlRenderTargetOfferTests.R5G6B5, 0, 5, 6, 5)]
    [InlineData(EnbOpenGlRenderTargetOfferTests.A1R5G5B5, 1, 5, 5, 5)]
    [InlineData(EnbOpenGlRenderTargetOfferTests.A4R4G4B4, 4, 4, 4, 4)]
    public void A_target_keeps_the_channels_of_its_format(uint format, int alpha, int red, int green, int blue)
        => driver.Run(s =>
        {
            var texture = s.BindTarget(8, 8, format);
            s.State(0x1A, 0);
            const uint drawn = 0xD0355A93;
            s.Rect(0, 0, 8, 8, 0.5f, drawn);
            s.BindWindow();
            s.ShowTexture(texture);
            s.Rect(-0.5f, -0.5f, 7.5f, 7.5f, 0.5f);
            var p = s.Window();
            for (int i = 0; i < 4; i++)
            {
                int bits = new[] { blue, green, red, alpha }[i], value = (int)(drawn >> i * 8 & 0xFF), read = (int)(p[4, 4] >> i * 8 & 0xFF);
                if (bits == 0) { Assert.Equal(255, read); continue; }
                Assert.True(Math.Abs(read - value) <= 255 / ((1 << bits) - 1) + 1, $"channel {i}: {read:X2}, drawn {value:X2} into {bits} bits");
                // The same everywhere: no dither pattern.
                for (int y = 0; y < 8; y++) for (int x = 0; x < 8; x++) Assert.Equal(p[4, 4], p[x, y]);
            }
        });

    // DESTALPHA (7) of a target without alpha is 1: the source is taken whole.
    [RealDriverTheory]
    [InlineData(EnbOpenGlRenderTargetOfferTests.X8R8G8B8, 0xFFu)]
    [InlineData(EnbOpenGlRenderTargetOfferTests.R5G6B5, 0xFFu)]
    [InlineData(EnbOpenGlRenderTargetOfferTests.A8R8G8B8, 0x40u)]
    public void The_destination_alpha_of_a_target_without_one_is_1(uint format, uint expected)
        => driver.Run(s =>
        {
            var texture = s.BindTarget(8, 8, format);
            s.Rect(0, 0, 8, 8, 0.5f, 0x40000000);
            s.State(0x1B, 1);
            s.State(0x13, 7);
            s.State(0x14, 1);
            s.Rect(0, 0, 8, 8, 0.5f, 0xFFFF0000);
            s.State(0x1B, 0);
            s.BindWindow();
            s.ShowTexture(texture);
            s.Rect(-0.5f, -0.5f, 7.5f, 7.5f, 0.5f);
            Assert.InRange(s.Window()[4, 4] >> 16 & 0xFF, expected - 1, expected);
        });

    /// <summary>A target that a stage without a texture leaves on its unit is read whole again after the target was drawn into a
    /// second time.</summary>
    [RealDriverFact]
    public void A_target_drawn_into_again_after_it_was_sampled_can_be_sampled_again()
        => driver.Run(s =>
        {
            var texture = s.BindTarget(8, 8);
            foreach (uint colour in new[] { 0xFF204060, 0xFF806040, 0xFF00FF00 })
            {
                s.Device.SetTexture(0, null);
                s.Stage(0, 2, 0, 0, 2, 0, 0);
                s.Device.SetRenderTarget(texture.GetSurfaceLevel(0), null);
                s.Target = (8, 8);
                s.Rect(0, 0, 8, 8, 0.5f, colour);
                s.BindWindow();
                s.ShowTexture(texture);
                s.Rect(-0.5f, -0.5f, 7.5f, 7.5f, 0.5f);
                s.Window().Is(colour, 4, 4, "sampled");
            }
        });

    private sealed class ModelState(EnbRenderObjClass model) : EnbRenderStateClass(null, 99, -1, 0)
    {
        public override EnbRenderStateClass Clone(IEnbRenderStateOwner owner) => throw new NotSupportedException();
        public override void Activate(EnbRslRenderObjClass host) { }
        public override EnbRenderObjClass GetRenderObj() => model;
    }

    // The box mesh of the tests, everything else from the installation.
    private sealed class BoxAndInstallation(IEnbFileFactory installation) : IEnbFileFactory
    {
        private readonly IEnbFileFactory _box = EnbOneRetailHostTests.Box;
        public IEnbFileClass? GetFile(string name) => _box.GetFile(name) ?? installation.GetFile(name);
        public void ReturnFile(IEnbFileClass file) { }
    }

    private const float Ground = -15.2f, Caster = -14f;
    private static EnbMatrix3D Facing(float x, float y, float z, float scale = 1)
        => new() { M12 = scale, M14 = x, M23 = scale, M24 = y, M31 = scale, M34 = z };

    /// <summary>Caster, target and receiver as the live MainView runs them: 00493D80 makes the 64 x 64 target when the caster comes
    /// into the scene, PreRenderProjectors draws the caster into it before the frame, the ground takes the projector's pass. The
    /// light comes from the right, so the shadow lies left of the caster; the ground is near it, because the gradient texture
    /// lets the shadow fade within the length 0093DBF0 gives the projection. 004941A0 sets a black material, but the caster's
    /// meshes set their own (0097A230) and 00917F70 leaves the ambient light of the last scene: the darker the scene, the darker
    /// the shadow.</summary>
    [InstalledRealDriverTheory]
    [InlineData((byte)0x58)] // the ground in the static culling system
    [InlineData((byte)0x48)] // and in the dynamic one
    public void An_object_throws_its_shadow_on_the_ground(byte ground)
    {
        driver.Run(s =>
        {
            var paths = EnbInstalledAssetLocator.TryLocate()!;
            var resolver = new EnbRetailFileResolver(Path.GetDirectoryName(paths.ClientExecutablePath)!, EnbMixResourceCatalog.LoadRetailPackages(paths.MixFilesDirectory)!);
            using var host = new EnbRetailStaticMeshes(new BoxAndInstallation(new EnbRetailFileFactory(resolver)), s.Device);
            host.CreateDevice(new EnbOpenGlD3D8(s.Gl, s.Device), s.Width, s.Height, EnbMissingTexture.Load(paths.ClientExecutablePath));
            EnbRslRenderObjClass Object(byte flags)
            {
                var mesh = host.Create("BOX.BOX", "box.w3d", out string? diagnostic) ?? throw new InvalidOperationException(diagnostic);
                var made = new EnbRslRenderObjClass(flags) { CurrentState = new ModelState(mesh) };
                made.SetModel(mesh);
                return made;
            }
            var scene = new EnbGameScene(false) { Ambient = new Vector3(0.1f) };
            scene.ProjectorManager!.DynamicProjectorsEnabled = true;
            scene.ProjectorManager.SetLightDirection(new Vector3(-0.8f, 0, -0.6f));
            EnbRslRenderObjClass caster = Object(0x28), receiver = Object(ground);
            scene.AddRenderObject(receiver);
            receiver.SetTransform(Facing(0, 0, Ground, 30));
            scene.AddRenderObject(caster);
            var camera = new EnbCameraClass();
            Assert.Equal(EnbOpenGlRenderTargetOfferTests.R5G6B5, caster.ShadowSource!.TexProject!.PeekTexture()!.Surface!.GetLevelDesc(0).Format);

            Func<float, float, float, uint> Frame()
            {
                scene.PreRenderProjectors(camera);
                s.CheckErrors("the shadow");
                EnbWW3D.BeginRender(true, true, new Vector3(0f, 1f, 0f), null);
                EnbWW3D.RenderScene(scene, camera, false, false, Vector3.Zero);
                EnbWW3D.EndRender(false);
                s.CheckErrors("the frame");
                var p = s.Window();
                return (x, y, z) => p[(int)((x / -z / camera.ViewPlaneMax.X + 1f) * 0.5f * s.Width),
                    (int)((1f - y / -z / camera.ViewPlaneMax.Y) * 0.5f * s.Height)] & 0xFFFFFF;
            }
            static int Light(uint c) => (int)((c >> 16 & 0xFF) + (c >> 8 & 0xFF) + (c & 0xFF));

            // The gradient texture comes from the installation while frames go by; until then a stand-in is drawn.
            caster.SetTransform(Facing(1, -3, Caster));
            for (int i = 0; i < 300 && Light(Frame()(-0.6f, -3.2f, Ground)) > 60; i++) Thread.Sleep(10);
            foreach (float x in new[] { 4f, 4f, -3f, 1f, 1f })
            {
                caster.SetTransform(Facing(x, -3, Caster));
                var at = Frame();
                float centre = x + (Ground - Caster) / 0.6f * 0.8f;
                uint lit = at(0, 3, Ground), dark = at(centre, -3.2f, Ground), beside = at(centre - 1.6f, -3, Ground), corner = at(centre - 0.9f, -2.1f, Ground);
                string seen = $"caster at {x}: lit {lit:X6}, shadow {dark:X6}, beside {beside:X6}, corner {corner:X6}";
                Assert.True(lit != 0x00FF00 && Light(lit) > 60, seen);
                // The triangle's shadow: dark inside, nothing beside it nor in the corner of its box that the triangle leaves free.
                Assert.True(Light(dark) < Light(lit) * 0.85f, seen);
                Assert.Equal((lit, lit), (beside, corner));
            }
            scene.RemoveRenderObject(caster);
            scene.RemoveRenderObject(receiver);
        });
    }
}
